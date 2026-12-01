// Copies text to the browser clipboard. Unity's systemCopyBuffer stays inside the WebGL sandbox.
mergeInto(LibraryManager.library, {
  AlkkagiCopyToClipboard: function (textPtr) {
    var text = UTF8ToString(textPtr);
    function fallback() {
      // Older browsers or no clipboard permission: a hidden textarea + execCommand still works.
      var area = document.createElement("textarea");
      area.value = text;
      area.style.position = "fixed";
      area.style.opacity = "0";
      document.body.appendChild(area);
      area.select();
      try { document.execCommand("copy"); } catch (e) {}
      document.body.removeChild(area);
    }
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(text).catch(fallback);
    } else {
      fallback();
    }
  }
});
