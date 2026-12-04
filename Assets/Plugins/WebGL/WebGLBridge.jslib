mergeInto(LibraryManager.library, {
  WebGLUnlockAudio: function () {
    try {
      var ctx = null;
      if (typeof WEBAudio !== "undefined" && WEBAudio.audioContext) {
        ctx = WEBAudio.audioContext;
      }
      if (ctx && ctx.state === "suspended" && typeof ctx.resume === "function") {
        ctx.resume();
      }
    } catch (e) {}
  },

  WebGLVibrate: function (ms) {
    try {
      if (typeof navigator !== "undefined" && typeof navigator.vibrate === "function") {
        navigator.vibrate(ms > 0 ? ms : 20);
      }
    } catch (e) {}
  }
});

