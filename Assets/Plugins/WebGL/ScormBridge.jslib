// Pont SCORM 1.2 pour un build WebGL lancé par le LMS (window.API recherché dans les cadres parents puis dans l'ouvreur).
var SafeGesturesScorm = {
  $SGScorm: {
    api: null,
    find: function (win) {
      var tries = 0;
      while (win && !win.API && win.parent && win.parent !== win && tries < 10) { win = win.parent; tries++; }
      return win && win.API ? win.API : null;
    },
    get: function () {
      if (!SGScorm.api) {
        SGScorm.api = SGScorm.find(window) || (window.opener ? SGScorm.find(window.opener) : null);
      }
      return SGScorm.api;
    }
  },
  SG_ScormInitialize: function () {
    var api = SGScorm.get();
    return api && String(api.LMSInitialize("")) === "true" ? 1 : 0;
  },
  SG_ScormSetValue: function (element, value) {
    var api = SGScorm.get();
    return api && String(api.LMSSetValue(UTF8ToString(element), UTF8ToString(value))) === "true" ? 1 : 0;
  },
  SG_ScormCommit: function () {
    var api = SGScorm.get();
    return api && String(api.LMSCommit("")) === "true" ? 1 : 0;
  },
  SG_ScormFinish: function () {
    var api = SGScorm.get();
    return api && String(api.LMSFinish("")) === "true" ? 1 : 0;
  }
};
autoAddDeps(SafeGesturesScorm, '$SGScorm');
mergeInto(LibraryManager.library, SafeGesturesScorm);
