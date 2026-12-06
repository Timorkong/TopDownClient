mergeInto(LibraryManager.library, {
  TopDownWS_Create: function (urlPtr, goPtr) {
    var url = UTF8ToString(urlPtr);
    var go = UTF8ToString(goPtr);
    try {
      var ws = new WebSocket(url);
      ws.binaryType = 'arraybuffer';
      ws.onopen = function () { SendMessage(go, 'OnWebGLOpen', ''); };
      ws.onmessage = function (event) {
        var bytes = new Uint8Array(event.data);
        var binary = '';
        for (var i = 0; i < bytes.length; i++) binary += String.fromCharCode(bytes[i]);
        SendMessage(go, 'OnWebGLMessage', btoa(binary));
      };
      ws.onerror = function () { SendMessage(go, 'OnWebGLError', 'websocket error'); };
      ws.onclose = function (event) { SendMessage(go, 'OnWebGLClose', String(event.code)); };
      window.__topdownWS = ws;
    } catch (error) {
      SendMessage(go, 'OnWebGLError', String(error));
    }
  },

  TopDownWS_Send: function (base64Ptr) {
    if (!window.__topdownWS || window.__topdownWS.readyState !== 1) return;
    var binary = atob(UTF8ToString(base64Ptr));
    var bytes = new Uint8Array(binary.length);
    for (var i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
    window.__topdownWS.send(bytes);
  },

  TopDownWS_Close: function () {
    if (window.__topdownWS) {
      window.__topdownWS.close();
      window.__topdownWS = null;
    }
  }
});
