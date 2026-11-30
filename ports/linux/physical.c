#include "physical.h"
#include <X11/Xlib.h>
#include <X11/XKBlib.h>
#include <X11/extensions/XInput2.h>
#include <string.h>

struct BuddyInput {
    Display *display;
    Window root;
    int extension, buttons;
    char codes[256][24];
    guint timer;
    BuddySend send;
    gpointer data;
};

static const struct { const char *xkb, *dom; } names[] = {
    {"ESC","Escape"},{"TLDE","Backquote"},{"AE11","Minus"},{"AE12","Equal"},
    {"BKSP","Backspace"},{"TAB","Tab"},{"AD11","BracketLeft"},{"AD12","BracketRight"},
    {"BKSL","Backslash"},{"CAPS","CapsLock"},{"AC10","Semicolon"},{"AC11","Quote"},
    {"RTRN","Enter"},{"LFSH","ShiftLeft"},{"RTSH","ShiftRight"},{"LSGT","IntlBackslash"},
    {"AB08","Comma"},{"AB09","Period"},{"AB10","Slash"},{"LCTL","ControlLeft"},
    {"LWIN","MetaLeft"},{"LALT","AltLeft"},{"SPCE","Space"},{"RALT","AltRight"},
    {"RWIN","MetaRight"},{"MENU","ContextMenu"},{"COMP","ContextMenu"},{"RCTL","ControlRight"},
    {"PRSC","PrintScreen"},{"SCLK","ScrollLock"},{"PAUS","Pause"},{"INS","Insert"},
    {"HOME","Home"},{"PGUP","PageUp"},{"DELE","Delete"},{"END","End"},{"PGDN","PageDown"},
    {"UP","ArrowUp"},{"LEFT","ArrowLeft"},{"DOWN","ArrowDown"},{"RGHT","ArrowRight"},
    {"NMLK","NumLock"},{"KPDV","NumpadDivide"},{"KPMU","NumpadMultiply"},
    {"KPSU","NumpadSubtract"},{"KPAD","NumpadAdd"},{"KPEN","NumpadEnter"},
    {"KPDL","NumpadDecimal"},{"KPEQ","NumpadEqual"},{"MUTE","AudioVolumeMute"},{"VOL-","AudioVolumeDown"},
    {"VOL+","AudioVolumeUp"},{"I148","LaunchApp2"}
};

static void physical_code(const char *name, char out[24]) {
    for (guint i=0;i<G_N_ELEMENTS(names);i++) {
        if (!strcmp(name,names[i].xkb)) {g_strlcpy(out,names[i].dom,24);return;}
    }
    if (strlen(name)==3 && !strncmp(name,"KP",2) && g_ascii_isdigit(name[2])) {
        g_snprintf(out,24,"Numpad%c",name[2]);return;
    }
    if (strlen(name)!=4 || !g_ascii_isdigit(name[2]) || !g_ascii_isdigit(name[3])) return;
    int n=(name[2]-'0')*10+name[3]-'0';
    if (!strncmp(name,"FK",2) && n>=1 && n<=24) g_snprintf(out,24,"F%d",n);
    if (!strncmp(name,"AE",2) && n>=1 && n<=10) g_snprintf(out,24,"Digit%d",n%10);
    const char *letters=NULL;
    if (!strncmp(name,"AD",2)) letters="QWERTYUIOP";
    if (!strncmp(name,"AC",2)) letters="ASDFGHJKL";
    if (!strncmp(name,"AB",2)) letters="ZXCVBNM";
    if (letters && n>=1 && n<=(int)strlen(letters)) g_snprintf(out,24,"Key%c",letters[n-1]);
}

static void load_codes(BuddyInput *input) {
    XkbDescPtr map=XkbGetKeyboard(input->display,XkbAllComponentsMask,XkbUseCoreKbd);
    if (!map || !map->names || !map->names->keys) {
        if (map) XkbFreeKeyboard(map,XkbAllComponentsMask,True);
        return;
    }
    memset(input->codes,0,sizeof(input->codes));
    for (int code=map->min_key_code;code<=map->max_key_code;code++) {
        char name[5]={0};memcpy(name,map->names->keys[code].name,4);
        physical_code(name,input->codes[code]);
    }
    XkbFreeKeyboard(map,XkbAllComponentsMask,True);
}

static void pointer(BuddyInput *input) {
    Window root,child;
    int x,y,wx,wy;
    unsigned mask;
    if (!XQueryPointer(input->display,input->root,&root,&child,&x,&y,&wx,&wy,&mask)) return;
    Screen *screen=DefaultScreenOfDisplay(input->display);
    char norm_x[G_ASCII_DTOSTR_BUF_SIZE], norm_y[G_ASCII_DTOSTR_BUF_SIZE], event[160];
    g_ascii_dtostr(norm_x,sizeof(norm_x),CLAMP((double)x/MAX(1,WidthOfScreen(screen)-1),0,1));
    g_ascii_dtostr(norm_y,sizeof(norm_y),CLAMP((double)y/MAX(1,HeightOfScreen(screen)-1),0,1));
    g_snprintf(event,sizeof(event),"{kind:'pointer',x:%s,y:%s,buttons:%d}",norm_x,norm_y,input->buttons);
    input->send(event,input->data);
}

static void button(BuddyInput *input,int number,gboolean down) {
    if (number>=4 && number<=7) {
        const char *wheel[]={"{kind:'wheel',dx:0,dy:-120}","{kind:'wheel',dx:0,dy:120}",
            "{kind:'wheel',dx:-120,dy:0}","{kind:'wheel',dx:120,dy:0}"};
        if (down) input->send(wheel[number-4],input->data);
        return;
    }
    int mask=number==1?1:number==2?4:number==3?2:0;
    if (!mask) return;
    if (down) input->buttons|=mask;else input->buttons&=~mask;
    pointer(input);
}

static gboolean dispatch(gpointer data) {
    BuddyInput *input=data;
    gboolean moved=FALSE;
    while (XPending(input->display)) {
        XEvent event;
        XNextEvent(input->display,&event);
        if (event.type==MappingNotify) {load_codes(input);continue;}
        if (event.type!=GenericEvent || event.xcookie.extension!=input->extension ||
            !XGetEventData(input->display,&event.xcookie)) continue;
        XIRawEvent *raw=event.xcookie.data;
        int type=event.xcookie.evtype,detail=raw->detail;
        if ((type==XI_RawKeyPress || type==XI_RawKeyRelease) &&
            detail>=0 && detail<256 && input->codes[detail][0]) {
            char payload[88];
            g_snprintf(payload,sizeof(payload),"{kind:'key',code:'%s',down:%s}",input->codes[detail],
                type==XI_RawKeyPress?"true":"false");
            input->send(payload,input->data);
        } else if (type==XI_RawMotion) moved=TRUE;
        else if (type==XI_RawButtonPress || type==XI_RawButtonRelease)
            button(input,detail,type==XI_RawButtonPress);
        XFreeEventData(input->display,&event.xcookie);
    }
    if (moved) pointer(input);
    return G_SOURCE_CONTINUE;
}

BuddyInput *buddy_input_open(BuddySend send,gpointer data) {
    Display *display=XOpenDisplay(NULL);
    if (!display) return NULL;
    int opcode,event,error,major=2,minor=1;
    if (!XQueryExtension(display,"XInputExtension",&opcode,&event,&error) ||
        XIQueryVersion(display,&major,&minor)!=Success) {XCloseDisplay(display);return NULL;}
    BuddyInput *input=g_new0(BuddyInput,1);
    input->display=display;input->root=DefaultRootWindow(display);input->extension=opcode;
    input->send=send;input->data=data;load_codes(input);
    return input;
}

void buddy_input_enable(BuddyInput *input,gboolean active) {
    if (!input || active==(input->timer!=0)) return;
    unsigned char bits[XIMaskLen(XI_LASTEVENT)]={0};
    XIEventMask mask={XIAllMasterDevices,sizeof(bits),bits};
    if (active) {
        XISetMask(bits,XI_RawKeyPress);XISetMask(bits,XI_RawKeyRelease);
        XISetMask(bits,XI_RawMotion);XISetMask(bits,XI_RawButtonPress);XISetMask(bits,XI_RawButtonRelease);
    }
    XISelectEvents(input->display,input->root,&mask,1);
    XSync(input->display,True);
    input->buttons=0;
    if (active) input->timer=g_timeout_add(16,dispatch,input);
    else {g_source_remove(input->timer);input->timer=0;}
}

void buddy_input_close(BuddyInput *input) {
    if (!input) return;
    buddy_input_enable(input,FALSE);XCloseDisplay(input->display);g_free(input);
}
