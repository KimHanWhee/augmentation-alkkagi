// Unity's WebGL text input cannot compose Hangul (no IME), so typing happens in a real HTML <input>
// laid over the Unity field. C# polls the text and state; only one box is open at a time.
mergeInto(LibraryManager.library, {
  AlkkagiInputOpen: function (textPtr, left, top, width, height, fontSize, maxLength) {
    var box = window.alkkagiInput;
    if (box) box.el.remove();

    var canvas = document.querySelector("#unity-canvas");
    var host = canvas.parentElement;
    var el = document.createElement("input");
    el.type = "text";
    el.value = UTF8ToString(textPtr);
    if (maxLength > 0) el.maxLength = maxLength;
    el.setAttribute("autocomplete", "off");
    el.setAttribute("spellcheck", "false");

    // Rect arrives as fractions of the canvas (top-left origin) so it works at any page size.
    var w = canvas.clientWidth, h = canvas.clientHeight;
    var s = el.style;
    s.position = "absolute";
    s.left = (canvas.offsetLeft + left * w) + "px";
    s.top = (canvas.offsetTop + top * h) + "px";
    s.width = (width * w) + "px";
    s.height = (height * h) + "px";
    s.boxSizing = "border-box";
    s.fontSize = (fontSize * h) + "px";
    s.fontFamily = "inherit";
    s.fontWeight = "600";
    s.textAlign = "center";
    s.color = "#1F2B52";
    s.background = "#FFFFFF";
    s.border = "3px solid #F2992E";
    s.borderRadius = "14px";
    s.outline = "none";
    s.padding = "0 12px";
    s.zIndex = "10";

    box = { el: el, state: 0 };
    window.alkkagiInput = box;
    el.addEventListener("keydown", function (e) {
      e.stopPropagation();
      // Enter while the IME is still composing only commits the syllable.
      if (e.key === "Enter" && !e.isComposing) { box.state = 2; el.blur(); }
      if (e.key === "Escape") el.blur();
    });
    el.addEventListener("blur", function () { if (box.state === 0) box.state = 1; });
    window.addEventListener("resize", function () { el.blur(); }, { once: true });
    host.appendChild(el);
    el.focus();
    el.setSelectionRange(el.value.length, el.value.length);
  },

  AlkkagiInputText: function () {
    var box = window.alkkagiInput;
    var text = box ? box.el.value : "";
    var size = lengthBytesUTF8(text) + 1;
    var buffer = _malloc(size);
    stringToUTF8(text, buffer, size);
    return buffer;
  },

  // 0 typing, 1 closed (clicked away / Esc), 2 submitted with Enter, -1 nothing open.
  AlkkagiInputState: function () {
    var box = window.alkkagiInput;
    return box ? box.state : -1;
  },

  AlkkagiInputClose: function () {
    var box = window.alkkagiInput;
    if (!box) return;
    box.el.remove();
    window.alkkagiInput = null;
  }
});
