// SavePop 宣传页可配置项
// 如需添加国内备用下载（如蓝奏云）或 B 站宣传视频链接，只需填写下方对应 URL 即可自动显示按钮。
window.SAVEPOP_CONFIG = {
  repo: "PanGucheng/SavePop",
  siteUrl: "https://pangucheng.github.io/SavePop/",
  fallbackVersion: "v1.4.0",
  fallbackSizeKB: 175,
  fallbackReleaseUrl: "https://github.com/PanGucheng/SavePop/releases/latest",
  fallbackDownloadUrl: "https://github.com/PanGucheng/SavePop/releases/latest/download/SavePop.exe",

  // 选填：国内网盘备用链接（例如蓝奏云免登录直链），留空时自动隐藏按钮
  mirrorDownloadUrl: "",
  mirrorLabelZh: "国内备用下载",
  mirrorLabelEn: "Mirror Download",

  // 选填：B 站演示视频链接，留空时自动隐藏按钮
  bilibiliUrl: "",
  bilibiliLabelZh: "观看 B 站演示视频",
  bilibiliLabelEn: "Watch Video Demo"
};
