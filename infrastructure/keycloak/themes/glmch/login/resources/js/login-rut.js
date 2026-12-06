/* Normaliza únicamente identificadores con forma de RUT. El correo se conserva intacto. */
(function (root) {
  "use strict";

  function normalizePmgmRutLoginIdentifier(value) {
    if (typeof value !== "string") return value;
    var candidate = value.trim();
    var match = /^([0-9]{1,3}(?:\\.[0-9]{3}){1,2}|[0-9]{1,8})-?([0-9kK])$/.exec(candidate);
    if (!match) return value;
    var body = match[1].replace(/\\./g, "").replace(/^0+/, "");
    if (!body || body.length > 8) return value;
    return body + "-" + match[2].toUpperCase();
  }

  // Exposed as a pure helper for the browser regression test.
  root.normalizePmgmRutLoginIdentifier = normalizePmgmRutLoginIdentifier;

  var doc = root.document;
  if (!doc) return;
  var field = doc.getElementById("username");
  if (!field || !field.form || field.form.dataset.pmgmRutNormalizeBound === "true") return;
  field.form.dataset.pmgmRutNormalizeBound = "true";
  field.form.addEventListener("submit", function () {
    field.value = normalizePmgmRutLoginIdentifier(field.value);
  }, true);
})(globalThis);
