using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Gerson.InputPet {
    sealed class PetSettings : Window {
        readonly Preferences draft;
        readonly Action<Preferences> preview;
        readonly Grid page;
        readonly ListBox families;
        readonly ComboBox layouts;
        readonly Slider petWidth,boardWidth;
        readonly TextBox petNumber,boardNumber;
        readonly RadioButton independent;
        readonly TextBlock status;
        readonly PetScene sample=new PetScene();
        readonly Grid previewArea=new Grid{MinWidth=PetScene.SceneWidth};
        bool syncing;

        public PetSettings(Preferences original,Action<Preferences> preview,Action<Preferences> save){
            this.preview=preview;draft=original.Copy();
            var assembly=Assembly.GetExecutingAssembly();
            using(var s=assembly.GetManifestResourceStream("Settings.xaml"))page=(Grid)XamlReader.Load(s);
            using(var s=assembly.GetManifestResourceStream("pet.ico"))
                Icon=BitmapFrame.Create(s,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            Content=page;Title=AppInfo.Name+" · 桌宠设置   v"+AppInfo.Version;
            Width=Math.Min(500,SystemParameters.WorkArea.Width);
            MaxHeight=SystemParameters.WorkArea.Height;
            MinWidth=Math.Min(370,Width);MinHeight=Math.Min(320,MaxHeight);
            SizeToContent=SizeToContent.Height;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;Topmost=true;
            sample.VerticalAlignment=VerticalAlignment.Bottom;
            previewArea.Children.Add(sample);
            Get<Viewbox>("PetPreview").Child=previewArea;
            status=Get<TextBlock>("Status");
            var startWithWindows=Get<CheckBox>("StartWithWindows");
            startWithWindows.IsChecked=draft.StartWithWindows;
            var autoUpdate=Get<CheckBox>("AutoUpdate");
            autoUpdate.IsChecked=draft.AutoUpdate;
            var skins=Get<ListBox>("Skins");
            var atlas=PetScene.Asset("skin-icons");
            skins.ItemsSource=Preferences.Characters.Select((name,index)=>new {
                Name=name, Portrait=Preferences.OctopusArms(name)>0?PetScene.Asset("octopus"):SkinIcon(atlas,index),
                Label=Preferences.IsAnimal(name)?name+"（半成品）":name,
                StatusVisibility=Preferences.IsAnimal(name)?Visibility.Visible:Visibility.Collapsed
            }).ToArray();
            skins.SelectedValue=draft.Character;
            families=Get<ListBox>("KeyboardFamily");families.ItemsSource=Layouts.Families;
            families.SelectedItem=draft.Template.Family;
            layouts=Get<ComboBox>("LayoutsList");
            ShowLayouts();
            petWidth=Get<Slider>("PetWidth");boardWidth=Get<Slider>("BoardWidth");
            petNumber=Get<TextBox>("PetNumber");boardNumber=Get<TextBox>("BoardNumber");
            independent=Get<RadioButton>("Independent");
            var standard=Get<RadioButton>("Standard");
            (draft.Independent?independent:standard).IsChecked=true;
            Refresh(false);
            skins.SelectionChanged+=(s,e)=>{if(skins.SelectedIndex>=0){draft.Character=Preferences.Characters[skins.SelectedIndex];Refresh(true);}};
            families.SelectionChanged+=(s,e)=>ShowLayouts();
            layouts.SelectionChanged+=(s,e)=>{var choice=layouts.SelectedItem as LayoutChoice;if(choice!=null){draft.Layout=choice.Name;Refresh(true);}};
            standard.Checked+=(s,e)=>{draft.Independent=false;Refresh(true);};
            independent.Checked+=(s,e)=>{if(draft.KeyboardWidth<=0)draft.KeyboardWidth=draft.DisplayedBoardWidth;draft.Independent=true;Refresh(true);};
            petWidth.ValueChanged+=(s,e)=>{if(!syncing){draft.Width=(int)petWidth.Value;Refresh(true);}};
            boardWidth.ValueChanged+=(s,e)=>{if(!syncing && draft.Independent){draft.KeyboardWidth=(int)boardWidth.Value;Refresh(true);}};
            BindNumber(petNumber,petWidth);BindNumber(boardNumber,boardWidth);
            foreach(int size in new[]{180,268,480}){
                int value=size;
                var b=new Button{Content=size+" px",Padding=new Thickness(8,2,8,2),MinHeight=24,FontSize=12,Margin=new Thickness(0,0,6,0)};
                b.Click+=(s,e)=>petWidth.Value=value;
                Get<StackPanel>("Presets").Children.Add(b);
            }
            Get<Button>("ImportButton").Click+=(s,e)=>Import();
            Get<Button>("SaveButton").Click+=(s,e)=>{
                if(!CommitNumber(petNumber,petWidth) || (draft.Independent && !CommitNumber(boardNumber,boardWidth)))return;
                draft.AutoUpdate=autoUpdate.IsChecked==true;
                draft.StartWithWindows=startWithWindows.IsChecked==true;
                try{save(draft.Copy());DialogResult=true;}catch(Exception ex){status.Text="保存失败："+ex.Message;}
            };
        }
        // The five 64 px tiles are arranged in Preferences.Characters order.
        static BitmapSource SkinIcon(BitmapSource atlas,int index){
            var icon=new CroppedBitmap(atlas,new Int32Rect(64*index,0,64,64));
            icon.Freeze();return icon;
        }
        T Get<T>(string name) where T:FrameworkElement{return (T)page.FindName(name);}
        void BindNumber(TextBox field,Slider slider){
            field.GotKeyboardFocus+=(s,e)=>field.SelectAll();
            field.LostKeyboardFocus+=(s,e)=>{if(field.IsEnabled)CommitNumber(field,slider);};
            field.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter){CommitNumber(field,slider);e.Handled=true;}};
        }
        bool CommitNumber(TextBox field,Slider slider){
            int n;
            if(!int.TryParse(field.Text,out n) || n<slider.Minimum || n>slider.Maximum){
                status.Text="宽度范围为 "+slider.Minimum+"–"+slider.Maximum+" px";return false;
            }
            slider.Value=n;return true;
        }
        void Refresh(bool publish){
            syncing=true;
            try{
                petWidth.Value=draft.Width;boardWidth.Value=draft.DisplayedBoardWidth;
                petNumber.Text=((int)petWidth.Value).ToString();boardNumber.Text=((int)boardWidth.Value).ToString();
                boardWidth.IsEnabled=boardNumber.IsEnabled=draft.Independent;
                status.Text="";
                sample.Configure(draft);sample.Reset();
                previewArea.MinHeight=sample.PreviewHeight;
                sample.HandPreview();
                if(publish)preview(draft);
            }finally{syncing=false;}
        }
        void ShowLayouts(){
            var choices=Layouts.All.Where(item=>item.Family==(string)families.SelectedItem).ToList();
            var selected=choices.FirstOrDefault(item=>item.Name==draft.Layout)??choices.FirstOrDefault();
            layouts.ItemsSource=choices;
            layouts.SelectedItem=selected;
        }
        void Import(){
            var dialog=new OpenFileDialog{Filter="键盘模板 (*.xml)|*.xml"};
            if(dialog.ShowDialog(this)!=true)return;
            try{
                var item=Layouts.ReadFile(dialog.FileName);
                if(Layouts.All.Any(x=>x.Name==item.Name))throw new FormatException("已存在同名模板");
                var directory=Path.Combine(Preferences.Folder,"layouts");Directory.CreateDirectory(directory);
                File.Copy(dialog.FileName,Path.Combine(directory,Guid.NewGuid().ToString("N")+".xml"));
                Layouts.All.Add(item);draft.Layout=item.Name;
                if(item.Family==(string)families.SelectedItem)ShowLayouts();
                else families.SelectedItem=item.Family;
                status.Text="";
            }catch(Exception e){status.Text="导入失败："+e.Message;}
        }
    }
}

