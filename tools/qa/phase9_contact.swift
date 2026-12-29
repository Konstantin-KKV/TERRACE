import AppKit
import WebKit

// Exercise only our generated static contact sheet inside an isolated WebKit
// view. The runner receives a local folder created by phase9_contact.py.
let directory = URL(fileURLWithPath: CommandLine.arguments[1], isDirectory:true)
let sheet = directory.appendingPathComponent("index.html")
let app = NSApplication.shared
let wide = CGFloat(Int(CommandLine.arguments[2])!)
let box = NSRect(x:0,y:0,width:wide,height:900)
let config = WKWebViewConfiguration()
config.websiteDataStore = .nonPersistent()
let view = WKWebView(frame:box,configuration:config)
let win = NSWindow(contentRect:box,styleMask:.borderless,backing:.buffered,defer:false)
win.contentView = view
final class LocalNavigation : NSObject, WKNavigationDelegate {
    func webView(_ page:WKWebView,didFinish navigation:WKNavigation!) {
        let test = """
        return (async () => {
        const assert=(cond,key)=>{if(!cond)throw Error(key)};
        const buttons=Array.from(document.querySelectorAll("nav button"));
        const all=Array.from(document.querySelectorAll("figure img"));
        assert(all.length===48 && buttons.length===8,"inventory");
        for (const img of all) {
          img.loading="eager";
          await img.decode();
          assert(img.naturalWidth===Number(img.getAttribute("width")) &&
            img.naturalHeight===Number(img.getAttribute("height")),"size");
        }
        let count=0;
        for (const b of buttons.slice(1)) {
          b.click();
          const articles=[...document.querySelectorAll("article:not([hidden])")];
          assert(articles.length>0 && articles.every(x=>x.dataset.group===b.dataset.group),"filter");
          count+=articles.length;
          const links=articles.map(x=>[...x.querySelectorAll("a")]).flat();
          links[0].click();
          const dlg=document.querySelector("dialog");
          assert(dlg.open && dlg.querySelector("img").src===links[0].href,"show");
          document.getElementById("prev").click();
          assert(dlg.querySelector("img").src===links.at(-1).href,"wrap");
          dlg.dispatchEvent(new KeyboardEvent("keydown",{key:" "}));
          assert(dlg.querySelector("img").src===links.at(-2).href,"toggle");
          document.getElementById("close").click();
          assert(!dlg.open,"close");
        }
        buttons[0].click();
        assert(count===24 && document.querySelectorAll("article[hidden]").length===0,"clear");
        assert(document.documentElement.scrollWidth<=window.innerWidth,"width");
        return [window.innerWidth,window.innerHeight,count,all.length].join(" ");
        })()
        """
        page.callAsyncJavaScript(test,arguments:[:],in:nil,in:.page) { result in
            switch result {
            case .success(let value):print("WEBKIT CONTACT PASS",value);exit(0)
            case .failure(let error):print(error as NSError);exit(1)
            }
        }
    }
}
let local = LocalNavigation()
view.navigationDelegate = local
view.loadFileURL(sheet, allowingReadAccessTo:directory)
DispatchQueue.main.asyncAfter(deadline:.now()+90) {print("WebKit time limit");exit(1)}
app.run()
