#include "physical.h"
#include <gtk/gtk.h>
#include <gdk/gdkx.h>
#include <webkit2/webkit2.h>
#include <string.h>
#include <stdio.h>

#ifndef BUDDY_DATA
#define BUDDY_DATA "/usr/share/jianshudazi"
#endif
#ifndef BUDDY_VERSION
#define BUDDY_VERSION "1.2.12"
#endif

typedef struct {
    GtkWidget *window,*menu,*visibility,*fallback;
    GtkStatusIcon *tray;
    WebKitWebView *view;
    BuddyInput *input;
    char *data_dir, *keyboard_path;
    const char *keyboard_template;
    const char *skin;
    gboolean ready,paused,smoke;
} Buddy;

static const struct {
    const char *title, *ids[2];
} keyboard_families[] = {
    {"Linux", {"linux", "linux-tkl"}},
    {"Windows", {"windows", "windows-tkl"}},
    {"macOS", {"macos", "macos-tkl"}}
};

static const char *saved_keyboard(const char *path) {
    g_autofree char *saved = NULL;
    if (g_file_get_contents(path, &saved, NULL, NULL)) {
        g_strstrip(saved);
        for (guint i = 0; i < G_N_ELEMENTS(keyboard_families); i++) {
            for (guint j = 0; j < G_N_ELEMENTS(keyboard_families[i].ids); j++) {
                const char *id = keyboard_families[i].ids[j];
                if (!strcmp(id, saved)) return id;
            }
        }
    }
    return "linux";
}

static char *find_assets(void) {
    // Keep the extracted .deb usable in a user's own prefix as well as under /usr.
    char *executable=g_file_read_link("/proc/self/exe",NULL);
    if (!executable) return g_strdup(BUDDY_DATA);
    char *bin=g_path_get_dirname(executable);
    char *dir=g_canonicalize_filename("../share/jianshudazi",bin);
    g_free(bin);g_free(executable);
    return dir;
}

static void error_dialog(const char *message) {
    GtkWidget *dialog=gtk_message_dialog_new(NULL,GTK_DIALOG_MODAL,GTK_MESSAGE_ERROR,GTK_BUTTONS_CLOSE,"%s",message);
    gtk_dialog_run(GTK_DIALOG(dialog));gtk_widget_destroy(dialog);
}

static void js(Buddy *buddy,const char *source) {
    webkit_web_view_run_javascript(buddy->view,source,NULL,NULL,NULL);
}

static void send_event(const char *event,gpointer data) {
    Buddy *buddy=data;
    if (!buddy->ready) return;
    char *script=g_strdup_printf("window.buddyInput(%s)",event);
    js(buddy,script);g_free(script);
}

static void set_skin(Buddy *buddy,const char *skin) {
    char payload[56];
    buddy->skin=skin;
    g_snprintf(payload,sizeof(payload),"{kind:'skin',skin:'%s'}",skin);
    send_event(payload,buddy);
}

static void apply_keyboard(Buddy *buddy) {
    if (!buddy->ready) return;
    g_autofree char *script = g_strdup_printf("window.keyBuddy.setKeyboardTemplate('%s')", buddy->keyboard_template);
    js(buddy, script);
}

static void keyboard_changed(GtkCheckMenuItem *item, Buddy *buddy) {
    if (!buddy->ready || !gtk_check_menu_item_get_active(item)) return;
    buddy->keyboard_template = g_object_get_data(G_OBJECT(item), "keyboard-id");
    apply_keyboard(buddy);
    g_autofree char *directory = g_path_get_dirname(buddy->keyboard_path);
    if (g_mkdir_with_parents(directory, 0700) != 0 ||
        !g_file_set_contents(buddy->keyboard_path, buddy->keyboard_template, -1, NULL))
        error_dialog("键盘已切换，但设置无法写入用户配置目录。");
}

static GtkWidget *keyboard_menu(Buddy *buddy) {
    const char *sizes[] = {"全尺寸", "无数字区"};
    GtkWidget *root = gtk_menu_item_new_with_label("键盘模板");
    GtkWidget *families = gtk_menu_new();
    GSList *group = NULL;
    for (guint i = 0; i < G_N_ELEMENTS(keyboard_families); i++) {
        GtkWidget *family = gtk_menu_item_new_with_label(keyboard_families[i].title);
        GtkWidget *menu = gtk_menu_new();
        for (guint j = 0; j < G_N_ELEMENTS(sizes); j++) {
            const char *id = keyboard_families[i].ids[j];
            GtkWidget *item = gtk_radio_menu_item_new_with_label(group, sizes[j]);
            group = gtk_radio_menu_item_get_group(GTK_RADIO_MENU_ITEM(item));
            g_object_set_data(G_OBJECT(item), "keyboard-id", (gpointer)id);
            if (!strcmp(id, buddy->keyboard_template)) gtk_check_menu_item_set_active(GTK_CHECK_MENU_ITEM(item), TRUE);
            g_signal_connect(item, "toggled", G_CALLBACK(keyboard_changed), buddy);
            gtk_menu_shell_append(GTK_MENU_SHELL(menu), item);
        }
        gtk_menu_item_set_submenu(GTK_MENU_ITEM(family), menu);
        gtk_menu_shell_append(GTK_MENU_SHELL(families), family);
    }
    gtk_menu_item_set_submenu(GTK_MENU_ITEM(root), families);
    return root;
}

static void sync_input(Buddy *buddy) {
    gboolean visible=gtk_widget_get_visible(buddy->window);
    gtk_menu_item_set_label(GTK_MENU_ITEM(buddy->visibility),visible?"隐藏桌宠":"显示桌宠");
    buddy_input_enable(buddy->input,buddy->ready && visible && !buddy->paused);
    if (!visible || buddy->paused) send_event("{kind:'reset'}",buddy);
}

static void toggle_visible(Buddy *buddy) {
    if (gtk_widget_get_visible(buddy->window)) gtk_widget_hide(buddy->window);
    else gtk_widget_show(buddy->window);
    sync_input(buddy);
}

static void pause_changed(GtkCheckMenuItem *item,Buddy *buddy) {
    buddy->paused=gtk_check_menu_item_get_active(item);sync_input(buddy);
}

static void skin_changed(GtkCheckMenuItem *item,Buddy *buddy) {
    if (gtk_check_menu_item_get_active(item)) set_skin(buddy,g_object_get_data(G_OBJECT(item),"skin"));
}

static gboolean pet_button(GtkWidget *widget,GdkEventButton *event,Buddy *buddy) {
    (void)widget;
    if (event->type!=GDK_BUTTON_PRESS) return FALSE;
    if (event->button == 3) {
        gtk_menu_popup_at_pointer(GTK_MENU(buddy->menu), (GdkEvent *)event);
        return TRUE;
    }
    if (event->button!=1) return FALSE;
    gtk_window_begin_move_drag(GTK_WINDOW(buddy->window),1,event->x_root,event->y_root,event->time);
    return TRUE;
}

static void tray_menu(GtkStatusIcon *icon,guint button,guint time,Buddy *buddy) {
    gtk_menu_popup(GTK_MENU(buddy->menu),NULL,NULL,gtk_status_icon_position_menu,icon,button,time);
}

static void fallback_visibility(GtkStatusIcon *icon,GParamSpec *spec,Buddy *buddy) {
    (void)spec;
    gtk_widget_set_visible(buddy->fallback,!gtk_status_icon_is_embedded(icon));
}

static GtkWidget *make_menu(Buddy *buddy) {
    GtkWidget *menu=gtk_menu_new();
    GtkWidget *title=gtk_menu_item_new_with_label("键鼠搭子 v" BUDDY_VERSION);
    gtk_widget_set_sensitive(title,FALSE);gtk_menu_shell_append(GTK_MENU_SHELL(menu),title);
    gtk_menu_shell_append(GTK_MENU_SHELL(menu), keyboard_menu(buddy));
    GSList *group=NULL;
    const char *labels[]={"工具箱","收音机","小相机","赤狐","奶油熊"},*skins[]={"box","radio","camera","fox","bear"};
    for (guint i=0;i<G_N_ELEMENTS(skins);i++) {
        GtkWidget *item=gtk_radio_menu_item_new_with_label(group,labels[i]);
        group=gtk_radio_menu_item_get_group(GTK_RADIO_MENU_ITEM(item));
        g_object_set_data(G_OBJECT(item),"skin",(gpointer)skins[i]);
        gtk_menu_shell_append(GTK_MENU_SHELL(menu),item);
        g_signal_connect(item,"toggled",G_CALLBACK(skin_changed),buddy);
    }
    gtk_menu_shell_append(GTK_MENU_SHELL(menu),gtk_separator_menu_item_new());
    GtkWidget *pause=gtk_check_menu_item_new_with_label("暂停键鼠联动");
    g_signal_connect(pause,"toggled",G_CALLBACK(pause_changed),buddy);
    gtk_menu_shell_append(GTK_MENU_SHELL(menu),pause);
    buddy->visibility=gtk_menu_item_new_with_label("隐藏桌宠");
    g_signal_connect_swapped(buddy->visibility,"activate",G_CALLBACK(toggle_visible),buddy);
    gtk_menu_shell_append(GTK_MENU_SHELL(menu),buddy->visibility);
    GtkWidget *quit=gtk_menu_item_new_with_label("退出键鼠搭子");
    g_signal_connect_swapped(quit,"activate",G_CALLBACK(gtk_widget_destroy),buddy->window);
    gtk_menu_shell_append(GTK_MENU_SHELL(menu),quit);
    gtk_widget_show_all(menu);
    return menu;
}

static void native_message(WebKitUserContentManager *manager,WebKitJavascriptResult *result,Buddy *buddy) {
    (void)manager;
    char *message=jsc_value_to_string(webkit_javascript_result_get_js_value(result));
    if (!strcmp(message,"ready") && !buddy->ready) {
        buddy->ready=TRUE;set_skin(buddy,buddy->skin);apply_keyboard(buddy);sync_input(buddy);
        if (buddy->smoke) {
            g_autofree char *probe = g_build_filename(buddy->data_dir, "smoke.js", NULL);
            g_autofree char *test = NULL;
            if (g_file_get_contents(probe, &test, NULL, NULL)) js(buddy, test);
            else g_printerr("Cannot load isolated smoke probe\n");
        }
    }
    if (buddy->smoke && g_str_has_prefix(message,"keybuddy-smoke-")) gtk_window_set_title(GTK_WINDOW(buddy->window),message);
    g_free(message);
}

static void loaded(WebKitWebView *view,WebKitLoadEvent phase,Buddy *buddy) {
    (void)view;
    if (phase!=WEBKIT_LOAD_FINISHED) return;
    js(buddy,"(()=>{const check=()=>{if(window.buddyReady===true && typeof window.buddyInput==='function')"
        "window.webkit.messageHandlers.native.postMessage('ready');else setTimeout(check,40);};check();})();");
}

static void released(GtkWidget *widget,Buddy *buddy) {
    (void)widget;
    buddy_input_close(buddy->input);buddy->input=NULL;buddy->ready=FALSE;
    if (buddy->tray) {gtk_status_icon_set_visible(buddy->tray,FALSE);g_clear_object(&buddy->tray);}
    buddy->window=NULL;
}

static void activate(GtkApplication *app,Buddy *buddy) {
    if (buddy->window) {gtk_widget_show(buddy->window);sync_input(buddy);return;}
    buddy->input=buddy_input_open(send_event,buddy);
    if (!buddy->input) {error_dialog("此桌面未提供 X11 XInput 2。请登录 Xorg 会话后重试。");return;}
    buddy->window=gtk_application_window_new(app);
    GtkWindow *window=GTK_WINDOW(buddy->window);
    gtk_window_set_title(window,"键鼠搭子");gtk_window_set_default_size(window,460,249);
    gtk_window_set_decorated(window,FALSE);gtk_window_set_resizable(window,FALSE);
    gtk_window_set_keep_above(window,TRUE);gtk_window_set_accept_focus(window,FALSE);
    gtk_window_set_skip_taskbar_hint(window,TRUE);gtk_window_set_skip_pager_hint(window,TRUE);
    gtk_window_set_icon_name(window,"jianshudazi");
    GdkScreen *screen=gtk_widget_get_screen(buddy->window);
    GdkVisual *visual=gdk_screen_get_rgba_visual(screen);
    if (visual) gtk_widget_set_visual(buddy->window,visual);
    GtkCssProvider *css=gtk_css_provider_new();
    gtk_css_provider_load_from_data(css,"window#buddy {background:transparent;} button#pet-menu {padding:2px;min-width:20px;min-height:20px;}",-1,NULL);
    gtk_style_context_add_provider_for_screen(screen,GTK_STYLE_PROVIDER(css),GTK_STYLE_PROVIDER_PRIORITY_APPLICATION);
    g_object_unref(css);gtk_widget_set_name(buddy->window,"buddy");

    WebKitUserContentManager *manager=webkit_user_content_manager_new();
    g_autofree char *startup = g_strdup_printf("window.initialKeyboardTemplate = '%s'", buddy->keyboard_template);
    WebKitUserScript *script = webkit_user_script_new(startup, WEBKIT_USER_CONTENT_INJECT_TOP_FRAME,
        WEBKIT_USER_SCRIPT_INJECT_AT_DOCUMENT_START, NULL, NULL);
    webkit_user_content_manager_add_script(manager, script);
    webkit_user_script_unref(script);
    g_signal_connect(manager,"script-message-received::native",G_CALLBACK(native_message),buddy);
    webkit_user_content_manager_register_script_message_handler(manager,"native");
    buddy->view=WEBKIT_WEB_VIEW(webkit_web_view_new_with_user_content_manager(manager));
    g_object_unref(manager);
    GdkRGBA clear={0,0,0,0};webkit_web_view_set_background_color(buddy->view,&clear);
    gtk_widget_set_can_focus(GTK_WIDGET(buddy->view),FALSE);
    GtkWidget *overlay=gtk_overlay_new(),*surface=gtk_event_box_new();
    gtk_event_box_set_visible_window(GTK_EVENT_BOX(surface),FALSE);
    gtk_event_box_set_above_child(GTK_EVENT_BOX(surface),TRUE);
    gtk_widget_add_events(surface,GDK_BUTTON_PRESS_MASK);
    g_signal_connect(surface,"button-press-event",G_CALLBACK(pet_button),buddy);
    gtk_container_add(GTK_CONTAINER(surface),GTK_WIDGET(buddy->view));
    gtk_container_add(GTK_CONTAINER(overlay),surface);
    gtk_container_add(GTK_CONTAINER(window),overlay);

    buddy->menu=make_menu(buddy);
    buddy->fallback=gtk_menu_button_new();gtk_widget_set_name(buddy->fallback,"pet-menu");
    gtk_button_set_image(GTK_BUTTON(buddy->fallback),gtk_image_new_from_icon_name("open-menu-symbolic",GTK_ICON_SIZE_MENU));
    gtk_widget_set_tooltip_text(buddy->fallback,"键鼠搭子设置");
    gtk_widget_set_halign(buddy->fallback,GTK_ALIGN_END);gtk_widget_set_valign(buddy->fallback,GTK_ALIGN_START);
    gtk_menu_button_set_popup(GTK_MENU_BUTTON(buddy->fallback),buddy->menu);
    gtk_overlay_add_overlay(GTK_OVERLAY(overlay),buddy->fallback);
    g_autofree char *icon=g_build_filename(buddy->data_dir,"icon.png",NULL);
    buddy->tray=gtk_status_icon_new_from_file(icon);
    gtk_status_icon_set_tooltip_text(buddy->tray,"键鼠搭子");
    g_signal_connect_swapped(buddy->tray,"activate",G_CALLBACK(toggle_visible),buddy);
    g_signal_connect(buddy->tray,"popup-menu",G_CALLBACK(tray_menu),buddy);
    g_signal_connect(buddy->tray,"notify::embedded",G_CALLBACK(fallback_visibility),buddy);
    g_signal_connect(buddy->view,"load-changed",G_CALLBACK(loaded),buddy);
    g_signal_connect(window,"destroy",G_CALLBACK(released),buddy);
    GdkMonitor *monitor=gdk_display_get_primary_monitor(gtk_widget_get_display(buddy->window));
    if (monitor) {
        GdkRectangle area;gdk_monitor_get_workarea(monitor,&area);
        gtk_window_move(window,area.x+MAX(0,area.width-480),area.y+MAX(0,area.height-269));
    }
    gtk_widget_show_all(buddy->window);fallback_visibility(buddy->tray,NULL,buddy);
    g_autofree char *stage=g_build_filename(buddy->data_dir,"stage.html",NULL);
    g_autofree char *uri=g_filename_to_uri(stage,NULL,NULL);
    if (uri && g_file_test(stage,G_FILE_TEST_IS_REGULAR)) webkit_web_view_load_uri(buddy->view,uri);
    else {g_printerr("Missing installed stage: %s\n",stage);if (!buddy->smoke) error_dialog("未找到桌宠画面文件。请重新解压或安装完整软件包。");gtk_widget_destroy(buddy->window);}
}

int main(int argc,char **argv) {
    Buddy buddy={.skin="box"};
    if (argc==2 && !strcmp(argv[1],"--version")) {printf("键鼠搭子 %s\n",BUDDY_VERSION);return 0;}
    if (argc==2 && !strcmp(argv[1],"--smoke")) {buddy.smoke=TRUE;argc=1;}
    const char *session=g_getenv("XDG_SESSION_TYPE");
    if (!g_strcmp0(session,"wayland") || ((!session || !*session) && g_getenv("WAYLAND_DISPLAY"))) {
        const char *why="键鼠搭子需要 X11 全局键鼠事件。请注销，在登录界面选择 Xorg / X11 会话后再启动。";
        fprintf(stderr,"%s\n",why);
        if (!buddy.smoke && gtk_init_check(NULL,NULL)) error_dialog(why);
        return 2;
    }
    if (!gtk_init_check(NULL,NULL) || !GDK_IS_X11_DISPLAY(gdk_display_get_default())) {
        fputs("无法连接 X11 桌面。请在已登录的 Xorg 会话中启动键鼠搭子。\n",stderr);return 2;
    }
    buddy.data_dir=find_assets();
    buddy.keyboard_path = g_build_filename(g_get_user_config_dir(), "jianshudazi", "keyboard-template", NULL);
    buddy.keyboard_template = saved_keyboard(buddy.keyboard_path);
    GtkApplication *app=gtk_application_new("com.guoxinseed.JianShuDaZi",buddy.smoke?G_APPLICATION_NON_UNIQUE:G_APPLICATION_FLAGS_NONE);
    g_signal_connect(app,"activate",G_CALLBACK(activate),&buddy);
    int status=g_application_run(G_APPLICATION(app),argc,argv);
    g_object_unref(app);g_free(buddy.data_dir);g_free(buddy.keyboard_path);return status;
}
