using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Gerson.InputPet {
    // Pose samples come from the same camera, geometry and materials as the web
    // renderer. Only the toolbox hardware is sampled; the live eyes and input
    // animation are still drawn on the desktop for each individual event.
    sealed class BoxAppearance {
        static readonly Lazy<PoseLibrary> collection = new Lazy<PoseLibrary>(()=>new PoseLibrary());
        readonly PoseSurface lid, gripRising, gripFalling, tongue;
        readonly Geometry outsideTongue;
        readonly BitmapSource foot, deck, handle;
        readonly BitmapSource body;
        const int HandlePivot = 111;
        static readonly Rect portrait = new Rect(0, 0, 640, 520);

        public BoxAppearance(BitmapSource source) {
            body = source;
            foot = Cut(source, 0, 427, 640, 93);
            deck = Cut(source, 0, HandlePivot, 640, 520-HandlePivot);
            handle = Cut(source, 0, 0, 640, HandlePivot);
            var tracks = collection.Value.Tracks;
            lid = new PoseSurface(tracks[0]);
            gripRising = new PoseSurface(tracks[4], tracks[1]);
            gripFalling = new PoseSurface(tracks[4], tracks[2]);
            tongue = new PoseSurface(tracks[3]);
            outsideTongue = Geometry.Combine(new RectangleGeometry(portrait),
                new RectangleGeometry(tracks[3].Bounds), GeometryCombineMode.Exclude, null);
            outsideTongue.Freeze();
        }

        static BitmapSource Cut(BitmapSource image, int x, int y, int width, int height) {
            var crop = new CroppedBitmap(image, new Int32Rect(x,y,width,height));
            crop.Freeze(); return crop;
        }

        sealed class PoseLibrary {
            public readonly PoseTrack[] Tracks;
            readonly float[] rising, falling;

            public PoseLibrary() {
                using (var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("box-hardware.bin"))
                using (var reader=new BinaryReader(stream)) {
                    if (reader.ReadUInt32()!=0x3458424B) throw new InvalidDataException("Invalid toolbox artwork.");
                    reader.ReadBytes(32); // Identifies the source geometry and materials.
                    int count=reader.ReadInt32(); rising=new float[count];falling=new float[count];
                    for(int i=0;i<count;i++){rising[i]=reader.ReadSingle();falling[i]=reader.ReadSingle();}
                    Tracks=new PoseTrack[5];
                    for(int i=0;i<Tracks.Length;i++)Tracks[i]=new PoseTrack(reader);
                }
            }

            public double GripWeight(double angle,double handle,bool opening) {
                var limits=opening?rising:falling;
                double step=Math.Max(0,Math.Min(1,angle))*(limits.Length-1);
                int i=(int)step;double t=step-i;
                double limit=limits[i]*(1-t)+limits[Math.Min(i+1,limits.Length-1)]*t;
                double neutral=.32*angle;
                return Math.Abs(limit-neutral)<1e-6?0:(handle-neutral)/(limit-neutral);
            }
        }

        public void Draw(DrawingContext dc, Expression pose) {
            if (pose.Lid > 0) {
                dc.DrawImage(foot,new Rect(0,427,640,93));
                lid.Draw(dc,pose.Lid,0);
                bool opening=pose.Handle<=.32*pose.Lid;
                var grip=opening?gripRising:gripFalling;
                grip.Draw(dc,pose.Lid,collection.Value.GripWeight(pose.Lid,pose.Handle,opening));
                return;
            }
            if (pose.Latch > 0) dc.PushClip(outsideTongue);
            if (pose.Handle * HandlePivot * .16 < .01) {
                dc.DrawImage(body,portrait);
            } else {
                dc.DrawImage(deck,new Rect(0,HandlePivot,640,520-HandlePivot));
                double height=HandlePivot*(1-.16*pose.Handle);
                dc.DrawImage(handle,new Rect(0,HandlePivot-height,640,height));
            }
            if (pose.Latch > 0) {
                dc.Pop(); tongue.Draw(dc,pose.Latch,0);
            }
        }

        sealed class PoseTrack {
            public readonly Rect Bounds;
            public readonly int Count, Width, Height;
            readonly bool photographic;
            readonly byte[] rest, active;
            readonly byte[][] pixels, alpha;
            readonly Dictionary<int,byte[]> cache = new Dictionary<int,byte[]>();
            readonly Queue<int> insertionOrder = new Queue<int>();

            public PoseTrack(BinaryReader reader) {
                int x=reader.ReadInt32(), y=reader.ReadInt32();
                Width=reader.ReadInt32(); Height=reader.ReadInt32();
                Bounds=new Rect(x,y,Width,Height); Count=reader.ReadInt32();
                photographic=reader.ReadInt32()!=0;
                rest=Inflate(ReadBlob(reader),Width*Height*4);
                active=Inflate(ReadBlob(reader),Width*Height);
                pixels=new byte[Count][]; alpha=new byte[Count][];
                for (int i=1;i<Count;i++) {
                    pixels[i]=ReadBlob(reader);
                    if (photographic) alpha[i]=ReadBlob(reader);
                }
            }

            static byte[] ReadBlob(BinaryReader reader) {
                int count=reader.ReadInt32();
                if(count<0 || count>32*1024*1024)throw new InvalidDataException("Invalid toolbox image size.");
                byte[] bytes=reader.ReadBytes(count);
                if(bytes.Length!=count)throw new EndOfStreamException();
                return bytes;
            }

            static byte[] Inflate(byte[] packed,int length) {
                byte[] data=new byte[length];
                using (var stream=new DeflateStream(new MemoryStream(packed,false),CompressionMode.Decompress)) {
                    int offset=0;
                    while (offset<length) {
                        int read=stream.Read(data,offset,length-offset);
                        if(read==0)throw new EndOfStreamException();
                        offset+=read;
                    }
                }
                return data;
            }

            byte[] Photo(int index) {
                byte[] color=new byte[Width*Height*3];
                using (var stream=new MemoryStream(pixels[index],false)) {
                    var jpeg=new JpegBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                    var source=new FormatConvertedBitmap(jpeg.Frames[0],PixelFormats.Bgr24,null,0);
                    source.CopyPixels(color,Width*3,0);
                }
                byte[] coverage=Inflate(alpha[index],Width*Height), output=(byte[])rest.Clone();
                for (int p=0;p<coverage.Length;p++) {
                    if(active[p]==0)continue;
                    int a=coverage[p],dst=p*4,src=p*3;
                    output[dst]=(byte)((color[src]*a+127)/255);
                    output[dst+1]=(byte)((color[src+1]*a+127)/255);
                    output[dst+2]=(byte)((color[src+2]*a+127)/255);
                    output[dst+3]=(byte)a;
                }
                return output;
            }

            byte[] Exact(int index) {
                byte[] delta=Inflate(pixels[index],rest.Length);
                for(int i=0;i<delta.Length;i++)delta[i]=unchecked((byte)(delta[i]+rest[i]));
                return delta;
            }

            public byte[] Frame(int index) {
                if(index==0)return rest;
                byte[] result;
                if(cache.TryGetValue(index,out result))return result;
                result=photographic?Photo(index):Exact(index);
                if(insertionOrder.Count>=4)cache.Remove(insertionOrder.Dequeue());
                cache.Add(index,result);insertionOrder.Enqueue(index);return result;
            }
        }

        sealed class PoseSurface {
            readonly PoseTrack primary, secondary;
            readonly byte[] buffer;
            WriteableBitmap bitmap;
            int lastProgress=-1, lastBlend=-1;

            public PoseSurface(PoseTrack primary,PoseTrack secondary=null) {
                this.primary=primary;this.secondary=secondary;
                buffer=new byte[primary.Width*primary.Height*4];
            }

            static int Unit(double value,int steps) {
                return (int)Math.Round(Math.Min(1,Math.Max(0,value))*steps);
            }

            public void Draw(DrawingContext dc,double progress,double bias) {
                // Blend premultiplied samples before compositing. Drawing two
                // translucent silhouettes over the desktop would leave a dark rim.
                int position=Unit(progress,(primary.Count-1)*256), blend=Unit(bias,256);
                if(position!=lastProgress || blend!=lastBlend) {
                    Update(position,blend);
                    lastProgress=position;lastBlend=blend;
                }
                dc.DrawImage(bitmap,primary.Bounds);
            }

            void Update(int position,int blend) {
                int index=position/256, fraction=position%256;
                int next=fraction==0?index:index+1;
                var a=primary.Frame(index);var b=primary.Frame(next);
                byte[] output=buffer;
                if (secondary==null || blend==0) {
                    if(fraction==0)output=a;
                    else for(int i=0;i<buffer.Length;i++)
                        buffer[i]=(byte)((a[i]*(256-fraction)+b[i]*fraction+128)>>8);
                } else {
                    var c=secondary.Frame(index);var d=secondary.Frame(next);
                    int wa=(256-fraction)*(256-blend),wb=fraction*(256-blend);
                    int wc=(256-fraction)*blend,wd=fraction*blend;
                    for(int i=0;i<buffer.Length;i++)
                        buffer[i]=(byte)((a[i]*wa+b[i]*wb+c[i]*wc+d[i]*wd+32768)>>16);
                }
                if(bitmap==null)bitmap=new WriteableBitmap(primary.Width,primary.Height,96,96,PixelFormats.Pbgra32,null);
                bitmap.WritePixels(new Int32Rect(0,0,primary.Width,primary.Height),output,primary.Width*4,0);
            }
        }
    }
}
