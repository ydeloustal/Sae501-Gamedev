// Lecture directe du Gamepad API (cf. GUIDE-IA-TABLE-COCKTAIL.md §3.4) :
// relu à chaque frame, manette DragonRise/0079 en priorité, sinon la première non nulle.
// Renvoie un masque de bits : bit N = bouton BN enfoncé (N = 0..11).
mergeInto(LibraryManager.library, {
  AnatidaeButtons: function () {
    if (!navigator.getGamepads) return 0;
    var pads = navigator.getGamepads();
    var pad = null, first = null;
    for (var i = 0; i < pads.length; i++) {
      var p = pads[i];
      if (!p) continue;
      if (!first) first = p;
      if (/DragonRise|0079/i.test(p.id)) { pad = p; break; }
    }
    pad = pad || first;
    if (!pad) return 0;
    var mask = 0;
    for (var n = 0; n < 12 && n < pad.buttons.length; n++) {
      var b = pad.buttons[n];
      if (b && b.pressed) mask |= (1 << n);
    }
    return mask;
  }
});
