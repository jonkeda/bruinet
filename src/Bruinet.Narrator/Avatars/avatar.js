// What every avatar Bruinet brings shares: the clock, the tracks, the blinking. A page is a drawing with
// parts that have these ids, each one optional:
//   mouth-R mouth-M mouth-S mouth-A mouth-W mouth-O mouth-U mouth-F mouth-L   one is shown at a time
//   pupils   moved towards what is acted on (data-reach-x, data-reach-y: how far, in the drawing's units)
//   lids     shown for a blink
//   brows    lifted while talking
//   head     swayed a little, lifted with the voice (transform-origin is the page's)
//   all      comes in over the first half second
// window.bruinetDraw(state), when the page has one, is called after them for anything else.
// The picture is set for one moment at a time: window.bruinetFrame(seconds) reads window.bruinetData
// { fps, mouth: [0..1 per frame], look: [[dx, dy] per frame], shape: "one letter per frame, - for none" }.
(function () {
  var data = window.bruinetData || { fps: 15, mouth: [], look: [], shape: '' };
  var shapes = 'RMSAWOUFL';
  // A drawing that has no part for a shape shows the nearest one it has.
  var nearest = { M: 'R', S: 'A', A: 'W', W: 'A', O: 'A', U: 'O', F: 'S', L: 'A', R: 'M' };
  var opening = { R: 0, M: 0, S: 0.3, A: 0.7, W: 1, O: 0.65, U: 0.3, F: 0.2, L: 0.45 };
  var element = function (id) { return document.getElementById(id); };
  var frameOf = function (seconds) { return Math.max(0, Math.round(seconds * data.fps)); };
  var loudAt = function (frame) { return data.mouth && frame >= 0 && frame < data.mouth.length ? data.mouth[frame] : 0; };
  var lookAt = function (frame) { return data.look && frame < data.look.length ? data.look[frame] : [0, 0]; };
  var cueAt = function (frame) {
    var cue = data.shape && frame >= 0 && frame < data.shape.length ? data.shape.charAt(frame) : '-';
    return shapes.indexOf(cue) >= 0 ? cue : null;
  };

  // The mouth of a frame: the voice's own shape where it gave one, otherwise one by how loud the line is.
  var shapeAt = function (frame) {
    var cue = cueAt(frame);
    if (cue) { return cue; }
    var loud = 0.25 * loudAt(frame - 1) + 0.5 * loudAt(frame) + 0.25 * loudAt(frame + 1);
    return loud < 0.06 ? 'R' : loud < 0.3 ? 'S' : loud < 0.62 ? 'A' : 'W';
  };
  var openingAt = function (frame) {
    return cueAt(frame) ? opening[cueAt(frame)] : loudAt(frame);
  };

  var show = function (shape) {
    var drawn = element('mouth-' + shape) ? shape : nearest[shape];
    drawn = element('mouth-' + drawn) ? drawn : 'R';
    for (var index = 0; index < shapes.length; index++) {
      var part = element('mouth-' + shapes.charAt(index));
      if (part) { part.setAttribute('visibility', shapes.charAt(index) === drawn ? 'visible' : 'hidden'); }
    }
  };

  window.bruinetFrame = function (seconds) {
    var frame = frameOf(seconds);
    var shape = shapeAt(frame);
    var open = 0.25 * openingAt(frame - 1) + 0.5 * openingAt(frame) + 0.25 * openingAt(frame + 1);
    var talking = shape !== 'R' || open > 0.06;
    show(shape);

    // The eyes: towards what is being done, eased from one frame to the next by the track itself.
    var look = lookAt(frame);
    var pupils = element('pupils');
    if (pupils) {
      var reachX = parseFloat(pupils.getAttribute('data-reach-x') || '4');
      var reachY = parseFloat(pupils.getAttribute('data-reach-y') || '3');
      pupils.setAttribute('transform', 'translate(' + (look[0] * reachX).toFixed(2) + ' ' + (look[1] * reachY).toFixed(2) + ')');
    }

    // A blink every few seconds, never in the same place twice running.
    var blink = (seconds + 1.1) % 3.7 < 0.14 || (seconds + 2.4) % 9.3 < 0.12;
    if (element('lids')) { element('lids').setAttribute('visibility', blink ? 'visible' : 'hidden'); }

    // The head: a slow sway, a little lift with each word, brows up while talking.
    var sway = Math.sin(seconds * 1.3) * 1.4 + Math.sin(seconds * 0.47) * 0.8 + look[0] * 2.2;
    if (element('head')) {
      element('head').setAttribute('transform', 'rotate(' + sway.toFixed(2) + ') translate(0 ' + (-open * 2.2).toFixed(2) + ')');
    }
    var lift = (talking ? -1.6 : 0) - open * 1.2;
    if (element('brows')) { element('brows').setAttribute('transform', 'translate(0 ' + lift.toFixed(2) + ')'); }

    // It comes in over the first half second.
    var entered = Math.min(1, seconds / 0.5);
    var eased = 1 - Math.pow(1 - entered, 3);
    if (element('all')) {
      element('all').setAttribute('transform', 'scale(' + (0.6 + 0.4 * eased).toFixed(3) + ')');
      element('all').setAttribute('opacity', eased.toFixed(3));
    }

    if (window.bruinetDraw) {
      window.bruinetDraw({ seconds: seconds, frame: frame, shape: shape, opening: open, talking: talking, look: look, blink: blink });
    }
  };

  window.bruinetFrame(0);
})();
