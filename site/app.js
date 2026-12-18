(() => {
  "use strict";

  const cfg = window.SAVEPOP_CONFIG || {};

  const i18n = {
    zh: {
      pageTitle: "SavePop — 按 Ctrl+S 保存文档后，顺手 Ctrl+C 直接粘贴文件",
      "nav.workflow": "工作流",
      "nav.features": "特性",
      "nav.preview": "外观",
      "nav.faq": "常见问题",
      "hero.badge": "Windows 11 / 10 x64 · 免安装单文件 · MIT 免费开源",
      "hero.title": '改完文档按 <kbd>Ctrl+S</kbd>，<br class="desktop-break" />顺手 <kbd>Ctrl+C</kbd> 直接粘贴文件',
      "hero.subtitle": "告别改完文件还要切回桌面层层翻文件夹的打断感。在 Word、Excel、PowerPoint、WPS 或 Edge 本地 PDF 中保存后，鼠标旁瞬时弹出浮窗，一键把文件本身放入剪贴板，去微信、QQ、钉钉、飞书或任意文件夹 Ctrl+V 即可发送。",
      "hero.downloadBtn": "免费下载 SavePop.exe",
      "hero.releasesBtn": "GitHub Releases",
      "hero.req": "无需安装运行库（系统内置 .NET 4.8）",
      "hero.offline": "0 联网 · 0 遥测",
      "hero.shaToggle": "查看 SHA-256 校验",
      "hero.shaFallback": "请以 GitHub Release 发布页校验值为准",
      "hero.copy": "复制",
      "hero.copied": "已复制",
      "hero.demoCaption": "SavePop 完整流程演示：Ctrl+S 保存 → Ctrl+C / 点击复制 → Ctrl+V 发送文件",
      "hero.pause": "暂停",
      "hero.play": "播放",
      "workflow.eyebrow": "极简连招",
      "workflow.title": "把 5 步翻文件夹，压缩成一个肌肉记忆",
      "workflow.desc": "不改变你原本的任何保存习惯，也不用背新快捷键。文件以 Windows 原生 CF_HDROP 格式写入剪贴板，与资源管理器 Ctrl+C 完全一致。",
      "workflow.or": "或",
      "workflow.click": "单击浮窗",
      "workflow.step1Title": "正常保存文档",
      "workflow.step1Desc": "在受支持的办公软件中编辑完直接按 Ctrl+S。若是新建文档首次另存为，SavePop 会静默等你保存完毕再弹出。",
      "workflow.step2Title": "复制文件本身",
      "workflow.step2Desc": "保存确认后，鼠标右下方瞬时弹出不抢焦点的「复制文件」浮窗。顺手再按 Ctrl+C 或轻点一下即可完成复制。",
      "workflow.step3Title": "直接粘贴发送",
      "workflow.step3Desc": "切到微信、QQ、钉钉、飞书、Teams、邮件或任意文件夹按下 Ctrl+V，文件本体立刻发出或拷贝到位。",
      "playground.tag": "在线体验浮窗动效",
      "playground.title": "点一下试试真实的 SavePop 浮窗反馈",
      "playground.desc": "还原桌面端 1:1 比例圆角浮窗与「轻环绘勾」成功动画，支持切换小图标模式。",
      "playground.simSave": "模拟 Ctrl+S 保存",
      "playground.compactMode": "小图标模式 (36×36)",
      "playground.docName": "Q4_项目汇报_终版.docx",
      "playground.statusReady": "已修改，等待保存…",
      "playground.statusSaved": "保存完成 ✓ 浮窗已就绪",
      "playground.statusCopied": "文件已写入剪贴板 ✓",
      "playground.copyBtn": "复制文件",
      "playground.copiedBtn": "已复制",
      "playground.hint": "点击上方浮窗按钮体验「轻环绘勾」反馈",
      "playground.hintCopied": "已将 Q4_项目汇报_终版.docx 放入剪贴板（演示模式），现在可去聊天框 Ctrl+V！",
      "features.eyebrow": "为真实办公环境打磨",
      "features.title": "轻量到几乎无感，严谨到绝不发错",
      "metrics.size": "独立单文件，零多余 DLL",
      "metrics.ram": "空闲常驻内存实测",
      "metrics.cpu": "空闲 CPU 占用",
      "metrics.network": "联网请求 / 遥测 / 按键记录",
      "features.appsTitle": "覆盖主流本地办公软件",
      "features.appsDesc": "无需安装任何插件，不修改办公软件配置，开箱即用。",
      "features.wpsChip": "WPS 文字 / 表格 / 演示（多标签 & 整合模式）",
      "features.edgeChip": "Microsoft Edge 本地 PDF",
      "features.accuracyTitle": "绝不猜路径，绝不发错同名旧版",
      "features.accuracyDesc": "通过独立 STA 线程调用 Windows 原生 COM (OBJID_NATIVEOM) 与 Edge UI Automation 读取真实文件路径，绝不靠窗口标题或最近记录猜测；复制前二次核对窗口、文档身份与本地可读性。",
      "features.uxTitle": "极速弹出、绝不抢焦点",
      "features.uxDesc": "瞬时弹出与 25 ms 轻淡出，不打断打字焦点；悬停自动暂停倒计时，点击外部、按 Esc、继续打字或切换窗口立即隐去。还可选「有选区时放行原软件文本复制」。",
      "features.nativeTitle": "纯原生 Win32 托盘，离线绿色免安装",
      "features.nativeDesc": "直接依托 Windows 10 / 11 内置的 .NET Framework 4.8，双击即运行、零临时解压、资源管理器重启自动恢复托盘图标；默认零配置文件落盘，可选当前用户开机自启，无需管理员权限。",
      "preview.eyebrow": "克制优雅的原生观感",
      "preview.title": "自适应深浅主题、高 DPI 与紧凑小图标模式",
      "preview.desc": "右键系统托盘中的 SavePop 蓝色图标，即可在原生 Windows 11 菜单中随时调整弹窗时长、小图标模式、复制反馈动画与中英语言。",
      "preview.t1Title": "键盘流自由定制",
      "preview.t1Desc": "自由开关弹窗期 Ctrl+C 复制及有选区时的行为",
      "preview.t2Title": "三档反馈动画",
      "preview.t2Desc": "轻环绘勾 / 轻盈浮现 / 关闭，按需选择",
      "preview.t3Title": "中英双语切换",
      "preview.t3Desc": "默认跟随系统语言，托盘内实时切换无需重启",
      "preview.t4Title": "多屏边界翻转",
      "preview.t4Desc": "自动适配高分屏缩放与屏幕边缘，永不裁切",
      "faq.eyebrow": "下载与使用答疑",
      "faq.title": "常见问题",
      "faq.q1": "首次双击运行提示 Windows Defender SmartScreen「已保护你的电脑」怎么办？",
      "faq.a1": "<p>由于 SavePop 是个人免费开源工具，未购买昂贵的商业代码签名证书，新下载首次运行时 Windows SmartScreen 可能会提示「未知发布者」。</p><ul><li><strong>方法一</strong>：在蓝色提示窗中点击<strong>「更多信息」</strong>→ 点击<strong>「仍要运行」</strong>即可永久放行。</li><li><strong>方法二</strong>：右键点击 <code>SavePop.exe</code> →<strong>「属性」</strong>→ 勾选底部的<strong>「解除锁定」</strong>后确定。</li></ul><p>所有正式版均由 GitHub Actions 从公开源码自动透明构建，你也可以核对本页顶部显示的 <code>SHA-256</code> 校验值。</p>",
      "faq.q2": "为什么程序只有 ~175 KB？需要额外装运行库吗？",
      "faq.a2": "<p><strong>不需要。</strong>SavePop 基于 Windows 10 和 Windows 11 系统原生自带的 <code>.NET Framework 4.8</code>（x64）编译，直接复用系统组件，因此既不需要下载几十 MB 的运行库，也不会在临时目录解压多余文件。</p>",
      "faq.q3": "软件安全吗？会联网、读取文档内容或记录我的按键吗？",
      "faq.a3": "<p><strong>100% 离线、零遥测、零按键记录。</strong></p><p>SavePop 在运行期间不会发起任何网络请求，不读取你的文档正文内容（仅查询文档保存路径），也不存储或输出任何键盘输入。全部源码以 MIT 协议公开在 GitHub，欢迎随时审计或自行编译。</p>",
      "faq.q4": "为什么有些时候按 Ctrl+S 不会弹出浮窗？",
      "faq.a4": "<p>SavePop 为防止误弹做了严格过滤，以下情况不会触发弹窗：</p><ul><li>当前软件不在支持列表内（目前支持 Word / Excel / PowerPoint / WPS 全套件 / Edge 本地 PDF）；</li><li>新建文档弹出「另存为」后被取消，或保存尚未真正完成；</li><li>文档仅位于纯网页/在线云端路径（例如 <code>https://...</code>）而无本地实体文件，或正在编辑 Edge 地址栏；</li><li>软件后台自动保存（SavePop 仅响应你主动按下的 <code>Ctrl+S</code>）。</li></ul>",
      "faq.q5": "绿色免安装，以后不想用了怎么彻底卸载？",
      "faq.a5": "<p>在系统托盘右键 SavePop 图标，若曾开启「开机自动启动」请先取消勾选，再点击「退出」，然后直接删除 <code>SavePop.exe</code> 即可。如果修改过托盘配置，可顺手删除 <code>%LocalAppData%\\SavePop\\settings.json</code>，不会残留任何系统垃圾。</p>",
      "bottomCta.title": "现在就把「翻文件夹」从日常工作流里删掉",
      "bottomCta.desc": "单文件双击即用，完全免费开源，随时可退。",
      "bottomCta.downloadBtn": "下载 SavePop.exe",
      "bottomCta.feedbackBtn": "提建议 / 适配新软件",
      "footer.madeBy": "由",
      "footer.openSource": "开源维护 · MIT License",
      "footer.note": "完全离线 · 无商业广告 · 源码透明可审计",
      "footer.changelog": "更新日志",
      "footer.docs": "使用文档",
      metaDownloadTemplate: "{version} · 约 {size} KB"
    },
    en: {
      pageTitle: "SavePop — Press Ctrl+S to Save, Then Ctrl+C to Copy the File",
      "nav.workflow": "Workflow",
      "nav.features": "Features",
      "nav.preview": "Preview",
      "nav.faq": "FAQ",
      "hero.badge": "Windows 11 / 10 x64 · Portable Single File · MIT Open Source",
      "hero.title": 'Save with <kbd>Ctrl+S</kbd>.<br class="desktop-break" />Copy the file with <kbd>Ctrl+C</kbd>.',
      "hero.subtitle": "Stop hunting through File Explorer every time you edit a document. Save in Word, Excel, PowerPoint, WPS, or Edge local PDF — a crisp non-focus-stealing button appears by your cursor so you can copy the actual file and Ctrl+V straight into any chat or folder.",
      "hero.downloadBtn": "Download SavePop.exe",
      "hero.releasesBtn": "GitHub Releases",
      "hero.req": "Zero runtime install (built-in .NET 4.8)",
      "hero.offline": "100% Offline · Zero Telemetry",
      "hero.shaToggle": "Verify SHA-256",
      "hero.shaFallback": "Check the official GitHub Release page for SHA-256",
      "hero.copy": "Copy",
      "hero.copied": "Copied",
      "hero.demoCaption": "SavePop Flow: Ctrl+S Save → Ctrl+C / Click Copy → Ctrl+V Paste File",
      "hero.pause": "Pause",
      "hero.play": "Play",
      "workflow.eyebrow": "Effortless Flow",
      "workflow.title": "Turn a 5-step folder hunt into muscle memory",
      "workflow.desc": "Keep your exact saving habit with zero new hotkeys to memorize. SavePop writes a native CF_HDROP payload to the Windows clipboard — identical to pressing Ctrl+C in File Explorer.",
      "workflow.or": "or",
      "workflow.click": "Click popup",
      "workflow.step1Title": "Save as usual",
      "workflow.step1Desc": "Finish editing in a supported desktop app and press Ctrl+S. For new unsaved documents, SavePop waits quietly until Save As finishes.",
      "workflow.step2Title": "Copy the file itself",
      "workflow.step2Desc": "Once saved, a floating button appears instantly beside your cursor without stealing focus. Press Ctrl+C or click it to copy.",
      "workflow.step3Title": "Paste anywhere",
      "workflow.step3Desc": "Switch to Teams, Slack, WeChat, Discord, email, or any folder and press Ctrl+V to send or copy the exact file.",
      "playground.tag": "Interactive Preview",
      "playground.title": "Try the SavePop floating button right here",
      "playground.desc": "A faithful 1:1 recreation of the desktop popup and its hollow ring-sweep checkmark animation, including Compact Icon Mode.",
      "playground.simSave": "Simulate Ctrl+S",
      "playground.compactMode": "Compact Icon Mode (36×36)",
      "playground.docName": "Q4_Report_Final.docx",
      "playground.statusReady": "Edited, waiting for save…",
      "playground.statusSaved": "Saved ✓ Popup ready",
      "playground.statusCopied": "File copied to clipboard ✓",
      "playground.copyBtn": "Copy File",
      "playground.copiedBtn": "Copied",
      "playground.hint": "Click the floating button above to preview the ring-sweep animation",
      "playground.hintCopied": "Q4_Report_Final.docx placed on clipboard (demo mode) — ready for Ctrl+V!",
      "features.eyebrow": "Built for Real Daily Work",
      "features.title": "Featherweight footprint. Zero guesswork.",
      "metrics.size": "Standalone EXE, zero loose DLLs",
      "metrics.ram": "Measured idle working set",
      "metrics.cpu": "Idle CPU usage",
      "metrics.network": "Network calls, telemetry, or keylogging",
      "features.appsTitle": "Native support for daily office apps",
      "features.appsDesc": "No add-ins required and never modifies your office app settings.",
      "features.wpsChip": "WPS Writer / Spreadsheets / Presentation (Multi-Tab)",
      "features.edgeChip": "Microsoft Edge Local PDF",
      "features.accuracyTitle": "Real paths only — never guesses by title",
      "features.accuracyDesc": "Queries real paths via dedicated STA COM (OBJID_NATIVEOM) and Edge UI Automation cache. Accurately distinguishes identically named files in different folders and re-verifies before copying.",
      "features.uxTitle": "Instant, crisp & never steals focus",
      "features.uxDesc": "Appears instantaneously with a 25 ms fade-out. Hover pauses the countdown; outside click, Esc, typing, or window switch hides it immediately. Optionally respects text selection on Ctrl+C.",
      "features.nativeTitle": "Pure Win32 tray & portable by design",
      "features.nativeDesc": "Targets Windows 10/11's built-in .NET Framework 4.8 with zero temp extraction, automatic Explorer restart tray recovery, on-demand settings persistence, and optional per-user auto-start.",
      "preview.eyebrow": "Native Look & Feel",
      "preview.title": "Automatic Light/Dark theme, High-DPI & Compact Mode",
      "preview.desc": "Right-click the blue SavePop icon in the system tray for a native Windows 11 menu to customize duration, compact mode, feedback animations, and language.",
      "preview.t1Title": "Keyboard-First Control",
      "preview.t1Desc": "Toggle Ctrl+C quick copy and selection override anytime",
      "preview.t2Title": "3 Feedback Animations",
      "preview.t2Desc": "Ring & Check, Gentle Fade, or Off",
      "preview.t3Title": "Live Bilingual UI",
      "preview.t3Desc": "Follows Windows language or switch live without restart",
      "preview.t4Title": "Multi-Monitor Safe",
      "preview.t4Desc": "High-DPI aware with automatic screen edge clamping",
      "faq.eyebrow": "Help & Trust",
      "faq.title": "Frequently Asked Questions",
      "faq.q1": "Windows Defender SmartScreen showed 'Unknown publisher' on first launch — is it safe?",
      "faq.a1": "<p>Yes. SavePop is an unsigned indie open-source utility without an expensive commercial code-signing certificate, so SmartScreen may warn on first run.</p><ul><li><strong>Option 1</strong>: Click <strong>More info</strong> → <strong>Run anyway</strong> in the SmartScreen prompt.</li><li><strong>Option 2</strong>: Right-click <code>SavePop.exe</code> → <strong>Properties</strong> → check <strong>Unblock</strong>.</li></ul><p>Every official release is transparently built from public source via GitHub Actions, and you can match the <code>SHA-256</code> hash shown above.</p>",
      "faq.q2": "How is it only ~175 KB? Do I need to install any runtime?",
      "faq.a2": "<p><strong>No runtime install needed.</strong> SavePop targets Windows 10/11's built-in <code>.NET Framework 4.8</code> (x64), so there's nothing extra to download and no temporary files extracted on startup.</p>",
      "faq.q3": "Is it private? Does it connect to the internet or log keystrokes?",
      "faq.a3": "<p><strong>100% offline, zero telemetry, zero keylogging.</strong></p><p>SavePop makes no network requests at runtime, never reads document contents (only file paths), and never stores keyboard input. All source code is MIT-licensed on GitHub.</p>",
      "faq.q4": "Why doesn't the popup show up for every Ctrl+S?",
      "faq.a4": "<p>SavePop strictly avoids false positives and skips:</p><ul><li>Unsupported apps (currently Word, Excel, PowerPoint, WPS Office, and Edge local PDFs);</li><li>Canceled or incomplete Save As dialogs;</li><li>Cloud/web-only URLs (like <code>https://...</code>) without a local file, or active Edge address-bar editing;</li><li>Background AutoSave events (only manual <code>Ctrl+S</code> triggers it).</li></ul>",
      "faq.q5": "How do I completely remove SavePop?",
      "faq.a5": "<p>Right-click the tray icon, disable Auto-start if enabled, click Exit, and delete <code>SavePop.exe</code>. If you changed tray settings, you may also remove <code>%LocalAppData%\\SavePop\\settings.json</code>.</p>",
      "bottomCta.title": "Remove folder-hunting from your daily workflow",
      "bottomCta.desc": "Single portable file, free & open-source forever.",
      "bottomCta.downloadBtn": "Download SavePop.exe",
      "bottomCta.feedbackBtn": "Request App Support",
      "footer.madeBy": "Built & maintained by",
      "footer.openSource": "· MIT License",
      "footer.note": "100% offline · No ads · Open source & auditable",
      "footer.changelog": "Changelog",
      "footer.docs": "Usage Guide",
      metaDownloadTemplate: "{version} · ~{size} KB"
    }
  };

  let currentLang = detectInitialLang();
  let releaseMeta = {
    version: cfg.fallbackVersion || "v1.4.0",
    sizeKB: cfg.fallbackSizeKB || 175,
    sha256: "",
    downloadUrl: cfg.fallbackDownloadUrl || "https://github.com/PanGucheng/SavePop/releases/latest/download/SavePop.exe",
    releaseUrl: cfg.fallbackReleaseUrl || "https://github.com/PanGucheng/SavePop/releases/latest"
  };

  let simState = "ready"; // ready | copied
  let simResetTimer = null;

  function detectInitialLang() {
    try {
      const saved = localStorage.getItem("savepop_lang");
      if (saved === "zh" || saved === "en") return saved;
    } catch (_) {}
    const navLang = (navigator.language || "zh").toLowerCase();
    return navLang.startsWith("zh") ? "zh" : "en";
  }

  function detectInitialTheme() {
    try {
      const saved = localStorage.getItem("savepop_theme");
      if (saved === "light" || saved === "dark") return saved;
    } catch (_) {}
    return window.matchMedia && window.matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light";
  }

  function applyTheme(theme) {
    document.documentElement.setAttribute("data-theme", theme);
    try {
      localStorage.setItem("savepop_theme", theme);
    } catch (_) {}
  }

  function t(key) {
    return (i18n[currentLang] && i18n[currentLang][key]) || key;
  }

  function updateReleaseUI() {
    const navVer = document.getElementById("nav-version");
    const dlMeta = document.getElementById("download-meta");
    const metricSize = document.getElementById("metric-size");
    const primaryBtn = document.getElementById("primary-download-btn");
    const bottomBtn = document.getElementById("bottom-download-btn");
    const releaseBtn = document.getElementById("github-release-btn");
    const shaValue = document.getElementById("sha-value");
    const shaCopyBtn = document.getElementById("sha-copy-btn");

    const roundedSize = Math.round(Number(releaseMeta.sizeKB) || 175);

    if (navVer) navVer.textContent = releaseMeta.version;
    if (dlMeta) {
      dlMeta.textContent = t("metaDownloadTemplate")
        .replace("{version}", releaseMeta.version)
        .replace("{size}", String(roundedSize));
    }
    if (metricSize) metricSize.textContent = `~${roundedSize} KB`;
    if (primaryBtn) primaryBtn.href = releaseMeta.downloadUrl;
    if (bottomBtn) bottomBtn.href = releaseMeta.downloadUrl;
    if (releaseBtn) releaseBtn.href = releaseMeta.releaseUrl;

    if (shaValue && shaCopyBtn) {
      if (releaseMeta.sha256) {
        shaValue.textContent = releaseMeta.sha256;
        shaCopyBtn.classList.remove("hidden");
      } else {
        shaValue.textContent = t("hero.shaFallback");
        shaCopyBtn.classList.add("hidden");
      }
    }
  }

  function updateOptionalButtons() {
    const mirrorBtn = document.getElementById("mirror-download-btn");
    const mirrorLabel = document.getElementById("mirror-btn-label");
    if (mirrorBtn && cfg.mirrorDownloadUrl) {
      mirrorBtn.href = cfg.mirrorDownloadUrl;
      mirrorBtn.classList.remove("hidden");
      if (mirrorLabel) {
        mirrorLabel.textContent = currentLang === "zh"
          ? (cfg.mirrorLabelZh || "国内备用下载")
          : (cfg.mirrorLabelEn || "Mirror Download");
      }
    }

    const biliBtn = document.getElementById("bilibili-btn");
    const biliLabel = document.getElementById("bilibili-btn-label");
    if (biliBtn && cfg.bilibiliUrl) {
      biliBtn.href = cfg.bilibiliUrl;
      biliBtn.classList.remove("hidden");
      if (biliLabel) {
        biliLabel.textContent = currentLang === "zh"
          ? (cfg.bilibiliLabelZh || "观看 B 站演示视频")
          : (cfg.bilibiliLabelEn || "Watch Video Demo");
      }
    }
  }

  function applyLanguage(lang) {
    currentLang = lang;
    document.documentElement.lang = lang === "zh" ? "zh-CN" : "en";
    document.title = t("pageTitle");

    const langLabel = document.getElementById("lang-label");
    if (langLabel) langLabel.textContent = lang === "zh" ? "EN" : "中";

    document.querySelectorAll("[data-i18n]").forEach((el) => {
      const key = el.getAttribute("data-i18n");
      if (key) el.textContent = t(key);
    });

    document.querySelectorAll("[data-i18n-html]").forEach((el) => {
      const key = el.getAttribute("data-i18n-html");
      if (key) el.innerHTML = t(key);
    });

    updateReleaseUI();
    updateOptionalButtons();
    updatePlaygroundLabels();
    updateVideoButtonLabel();

    try {
      localStorage.setItem("savepop_lang", lang);
    } catch (_) {}
  }

  function updatePlaygroundLabels() {
    const statusEl = document.getElementById("sim-doc-status");
    const popupLabel = document.getElementById("live-popup-label");
    const hintEl = document.getElementById("sim-hint");

    if (simState === "copied") {
      if (statusEl) statusEl.textContent = t("playground.statusCopied");
      if (popupLabel) popupLabel.textContent = t("playground.copiedBtn");
      if (hintEl) hintEl.textContent = t("playground.hintCopied");
    } else {
      if (statusEl) statusEl.textContent = t("playground.statusSaved");
      if (popupLabel) popupLabel.textContent = t("playground.copyBtn");
      if (hintEl) hintEl.textContent = t("playground.hint");
    }
  }

  function updateVideoButtonLabel() {
    const video = document.getElementById("demo-video");
    const label = document.getElementById("demo-play-label");
    if (!video || !label) return;
    label.textContent = video.paused ? t("hero.play") : t("hero.pause");
  }

  function initInteractivePlayground() {
    const popupBtn = document.getElementById("live-popup-btn");
    const simSaveBtn = document.getElementById("sim-save-btn");
    const compactToggle = document.getElementById("sim-compact-toggle");

    function triggerPopIn() {
      if (!popupBtn) return;
      clearTimeout(simResetTimer);
      simState = "ready";
      popupBtn.classList.remove("is-copied", "pop-in");
      void popupBtn.offsetWidth;
      popupBtn.classList.add("pop-in");
      updatePlaygroundLabels();
    }

    function triggerCopySuccess() {
      if (!popupBtn) return;
      clearTimeout(simResetTimer);
      simState = "copied";
      popupBtn.classList.remove("is-copied");
      void popupBtn.offsetWidth;
      popupBtn.classList.add("is-copied");
      updatePlaygroundLabels();

      simResetTimer = setTimeout(() => {
        simState = "ready";
        popupBtn.classList.remove("is-copied");
        updatePlaygroundLabels();
      }, 2400);
    }

    if (simSaveBtn) {
      simSaveBtn.addEventListener("click", triggerPopIn);
    }
    if (popupBtn) {
      popupBtn.addEventListener("click", triggerCopySuccess);
    }
    if (compactToggle && popupBtn) {
      compactToggle.addEventListener("change", () => {
        popupBtn.classList.toggle("compact", compactToggle.checked);
      });
    }
  }

  function initVideoControls() {
    const video = document.getElementById("demo-video");
    const gifFallback = document.getElementById("demo-gif-fallback");
    const playToggle = document.getElementById("demo-play-toggle");

    if (!video) return;

    video.addEventListener("error", () => {
      video.classList.add("hidden");
      if (gifFallback) gifFallback.classList.remove("hidden");
      if (playToggle) playToggle.classList.add("hidden");
    });

    if (playToggle) {
      playToggle.addEventListener("click", () => {
        if (video.paused) {
          video.play().catch(() => {});
        } else {
          video.pause();
        }
        updateVideoButtonLabel();
      });
    }

    video.addEventListener("play", updateVideoButtonLabel);
    video.addEventListener("pause", updateVideoButtonLabel);
  }

  function initShaSection() {
    const toggleBtn = document.getElementById("sha-toggle-btn");
    const shaBox = document.getElementById("sha-box");
    const copyBtn = document.getElementById("sha-copy-btn");

    if (toggleBtn && shaBox) {
      toggleBtn.addEventListener("click", () => {
        const isHidden = shaBox.classList.toggle("hidden");
        toggleBtn.setAttribute("aria-expanded", String(!isHidden));
      });
    }

    if (copyBtn) {
      copyBtn.addEventListener("click", async () => {
        if (!releaseMeta.sha256) return;
        try {
          await navigator.clipboard.writeText(releaseMeta.sha256);
          copyBtn.textContent = t("hero.copied");
          setTimeout(() => {
            copyBtn.textContent = t("hero.copy");
          }, 1600);
        } catch (_) {}
      });
    }
  }

  async function fetchVersionManifest() {
    try {
      const resp = await fetch("./version.json", { cache: "no-store" });
      if (!resp.ok) return;
      const data = await resp.json();
      if (data.version) releaseMeta.version = data.version;
      if (data.sizeKB) releaseMeta.sizeKB = data.sizeKB;
      if (data.sha256) releaseMeta.sha256 = data.sha256;
      if (data.releaseUrl) releaseMeta.releaseUrl = data.releaseUrl;
      if (data.sameOriginDownload && data.downloadPath) {
        releaseMeta.downloadUrl = data.downloadPath;
      } else if (data.releaseDownloadUrl) {
        releaseMeta.downloadUrl = data.releaseDownloadUrl;
      }
      updateReleaseUI();
    } catch (_) {
      // Local file:// preview or offline fallback — silently keep config defaults
    }
  }

  document.addEventListener("DOMContentLoaded", () => {
    applyTheme(detectInitialTheme());
    applyLanguage(currentLang);
    initInteractivePlayground();
    initVideoControls();
    initShaSection();
    fetchVersionManifest();

    const themeBtn = document.getElementById("theme-toggle");
    if (themeBtn) {
      themeBtn.addEventListener("click", () => {
        const curr = document.documentElement.getAttribute("data-theme");
        applyTheme(curr === "dark" ? "light" : "dark");
      });
    }

    const langBtn = document.getElementById("lang-toggle");
    if (langBtn) {
      langBtn.addEventListener("click", () => {
        applyLanguage(currentLang === "zh" ? "en" : "zh");
      });
    }
  });
})();
