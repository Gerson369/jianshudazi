import Cocoa
import WebKit
import CoreGraphics

final class Handle: NSView {
    override func mouseDown(with event:NSEvent) { window?.performDrag(with:event) }
}

final class Companion: NSObject, NSApplicationDelegate, WKNavigationDelegate {
    let checking = CommandLine.arguments.contains("--self-check")
    private var panel: NSPanel!
    private var web: WKWebView!
    private var status: NSStatusItem!
    private var menu = NSMenu()
    private var visible = true, paused = false, ready = false
    private var skin = UserDefaults.standard.string(forKey:"skin") ?? "box"
    private lazy var input = InputMonitor { [weak self] packet in self?.send(packet) }
    private var stageURL: URL!
    private var readyAttempts = 0

    func applicationDidFinishLaunching(_ notification: Notification) {
        guard let file=Bundle.main.url(forResource:"stage",withExtension:"html") else { fail("缺少离线动画页面");return }
        stageURL=file
        let area=NSScreen.main?.visibleFrame ?? NSRect(x:0,y:0,width:900,height:600)
        let width=min(460,area.width)
        panel=NSPanel(contentRect:NSRect(x:area.maxX-width,y:area.minY+12,width:width,height:width*0.54),
                      styleMask:[.borderless,.nonactivatingPanel],backing:.buffered,defer:false)
        panel.title="键鼠搭子"; panel.level = .floating; panel.isOpaque=false
        panel.backgroundColor = .clear; panel.hasShadow=false; panel.hidesOnDeactivate=false
        panel.collectionBehavior=[.canJoinAllSpaces,.fullScreenAuxiliary]; panel.isReleasedWhenClosed=false
        let root=NSView(frame:NSRect(origin:.zero,size:panel.frame.size))
        let config=WKWebViewConfiguration()
        config.websiteDataStore = .nonPersistent()
        web=WKWebView(frame:root.bounds,configuration:config)
        web.setValue(false,forKey:"drawsBackground")
        web.navigationDelegate=self; web.autoresizingMask=[.width,.height];root.addSubview(web)
        let drag=Handle(frame:root.bounds);drag.autoresizingMask=[.width,.height];root.addSubview(drag)
        panel.contentView=root
        if !checking {
            status=NSStatusBar.system.statusItem(withLength:NSStatusItem.variableLength)
            status.button?.title="⌨︎"; status.button?.toolTip="键鼠搭子";status.menu=menu
            if !["box","fox","bear"].contains(skin) { skin="box" }
            rebuildMenu()
            NSWorkspace.shared.notificationCenter.addObserver(self,selector:#selector(resumeInput),
                name:NSWorkspace.didWakeNotification,object:nil)
            NSWorkspace.shared.notificationCenter.addObserver(self,selector:#selector(resumeInput),
                name:NSWorkspace.sessionDidBecomeActiveNotification,object:nil)
        } else {
            panel.alphaValue=0.01
            DispatchQueue.main.asyncAfter(deadline:.now()+35){ self.fail("页面自检超时") }
        }
        panel.orderFrontRegardless()
        web.loadFileURL(file,allowingReadAccessTo:file.deletingLastPathComponent())
    }

    func webView(_ webView:WKWebView,decidePolicyFor navigationAction:WKNavigationAction,
                 decisionHandler:@escaping(WKNavigationActionPolicy)->Void) {
        decisionHandler(navigationAction.request.url?.standardizedFileURL == stageURL.standardizedFileURL ? .allow : .cancel)
    }
    func webView(_ webView:WKWebView,didFinish navigation:WKNavigation!) { checkReady() }
    func webView(_ webView:WKWebView,didFailProvisionalNavigation navigation:WKNavigation!,withError error:Error) {
        fail(error.localizedDescription)
    }
    func webViewWebContentProcessDidTerminate(_ view:WKWebView) {
        ready=false; readyAttempts=0; input.stop()
        view.loadFileURL(stageURL,allowingReadAccessTo:stageURL.deletingLastPathComponent())
    }

    private func checkReady(){
        web.evaluateJavaScript("window.buddyReady===true && typeof window.buddyInput==='function'") { value,error in
            if let error=error { self.fail(error.localizedDescription);return }
            guard (value as? Bool)==true else {
                self.readyAttempts += 1
                if self.readyAttempts >= 160 { self.fail("离线舞台未准备好");return }
                DispatchQueue.main.asyncAfter(deadline:.now()+0.1){ self.checkReady() };return
            }
            self.ready=true;self.send(["kind":"skin","skin":self.skin])
            if self.checking {
                guard physicalKeys[49]=="Space", physicalKeys[123]=="ArrowLeft",
                      physicalKeys[82]=="Numpad0",physicalKeys[62]=="ControlRight" else { self.fail("物理键位表无效");return }
                self.web.evaluateJavaScript("""
                  const stage = document.querySelector('canvas');
                  const accepted = window.buddyInput({kind:'key',code:'Space',down:true});
                  const button = window.buddyInput({kind:'pointer',x:0.5,y:0.4,buttons:1});
                  const wheel = window.buddyInput({kind:'wheel',dx:0,dy:3});
                  const direction = stage.dataset.status;
                  const reset = window.buddyInput({kind:'reset'});
                  accepted && button && wheel && reset && direction==='滚轮向下' && stage.dataset.status==='待机'
                  """) { success,error in
                    if error != nil || (success as? Bool) != true { self.fail(error?.localizedDescription ?? "舞台输入失败");return }
                    print("macOS: WKWebView loaded the offline stage and accepted key, pointer, wheel and reset.")
                    exit(EXIT_SUCCESS)
                }
            } else {
                self.updateInput()
                if !CGPreflightListenEventAccess() && !UserDefaults.standard.bool(forKey:"requestedInputAccess") {
                    UserDefaults.standard.set(true,forKey:"requestedInputAccess")
                    self.requestAccess()
                }
            }
        }
    }
    private func send(_ packet:BuddyEvent){
        guard ready,let bytes=try? JSONSerialization.data(withJSONObject:packet),
              let text=String(data:bytes,encoding:.utf8) else { return }
        web.evaluateJavaScript("void window.buddyInput(\(text))",completionHandler:nil)
    }
    private func fail(_ message:String){
        FileHandle.standardError.write(Data((message+"\n").utf8))
        if checking { exit(EXIT_FAILURE) }
        let alert=NSAlert();alert.messageText="键鼠搭子无法加载";alert.informativeText=message;alert.runModal()
        NSApp.terminate(nil)
    }

    @objc private func resumeInput() { input.stop();send(["kind":"reset"]);updateInput() }
    private func updateInput() {
        if ready && !paused && visible { _=input.start() }
        else {input.stop();send(["kind":"reset"])}
        rebuildMenu()
    }
    @discardableResult private func item(_ title:String,_ action:Selector)->NSMenuItem {
        let row=NSMenuItem(title:title,action:action,keyEquivalent:"");row.target=self;menu.addItem(row);return row
    }
    private func rebuildMenu(){
        menu.removeAllItems()
        let version=Bundle.main.object(forInfoDictionaryKey:"CFBundleShortVersionString") as? String ?? ""
        menu.addItem(withTitle:"键鼠搭子  \(version)",action:nil,keyEquivalent:"")
        if !input.running && !paused && visible {item("允许键鼠联动…",#selector(requestAccess))}
        menu.addItem(.separator())
        item(visible ? "隐藏桌宠":"显示桌宠",#selector(toggleVisible))
        item(paused ? "继续键鼠联动":"暂停键鼠联动",#selector(togglePause))
        for (id,name) in [("box","工具箱"),("fox","赤狐（半成品）"),("bear","奶油熊（半成品）")] {
            let row=item(name,#selector(selectSkin(_:)));row.representedObject=id;row.state=(id==skin ? .on:.off)
        }
        menu.addItem(.separator());item("退出",#selector(quit))
    }
    @objc private func selectSkin(_ sender:NSMenuItem){
        guard let next=sender.representedObject as? String else {return}
        skin=next;UserDefaults.standard.set(next,forKey:"skin");send(["kind":"skin","skin":next]);rebuildMenu()
    }
    @objc private func togglePause(){paused.toggle();updateInput()}
    @objc private func toggleVisible(){visible.toggle();if visible{panel.orderFrontRegardless()}else{panel.orderOut(nil)};updateInput()}
    @objc private func quit(){NSApp.terminate(nil)}
    @objc private func requestAccess(){
        if CGPreflightListenEventAccess(){updateInput();if input.running{return}}
        else if CGRequestListenEventAccess(){updateInput();if input.running{return}}
        let alert=NSAlert()
        alert.messageText="允许桌宠跟随键鼠"
        alert.informativeText="在系统设置的「隐私与安全性 → 输入监控」中允许「键鼠搭子」，然后从菜单重试。系统如果提示重新打开应用，请按提示操作。未授权时仍可看待机动画。"
        alert.addButton(withTitle:"打开输入监控");alert.addButton(withTitle:"稍后")
        if alert.runModal() == .alertFirstButtonReturn,
           let url=URL(string:"x-apple.systempreferences:com.apple.preference.security?Privacy_ListenEvent") { NSWorkspace.shared.open(url) }
    }
    func applicationWillTerminate(_ notification: Notification){input.stop();NSWorkspace.shared.notificationCenter.removeObserver(self)}
}

let app=NSApplication.shared
let companion=Companion()
app.setActivationPolicy(.accessory)
app.delegate=companion
app.run()
