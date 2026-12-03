mergeInto(LibraryManager.library, {
  BombermanInitializeWebTouch: function () {
    var canvas = Module['canvas'];
    if (!canvas || !('ontouchstart' in window || navigator.maxTouchPoints > 0))
      return 0;
    if (Module.bombermanWebTouch) return 1;

    var input = { events: [], touches: new Map() };
    Module.bombermanWebTouch = input;

    function reset() {
      input.events.length = 0;
      input.events.push([0, 5, 0, 0, 0, 0, 0]);
      input.touches.clear();
    }

    function record(event, phase) {
      var rect = canvas.getBoundingClientRect();
      if (!rect.width || !rect.height) { reset(); return; }
      var scaleX = canvas.width / rect.width;
      var scaleY = canvas.height / rect.height;
      function project(touch) {
        return [
          Math.round((touch.clientX - rect.left) * scaleX),
          Math.round((rect.bottom - touch.clientY) * scaleY)
        ];
      }
      var active = new Map();
      for (var i = 0; i < event.touches.length; i++) {
        var touch = event.touches[i];
        if (touch.target === canvas) {
          active.set(touch.identifier, project(touch));
        }
      }
      if (input.events.length > 128) reset();
      for (var i = 0; i < event.changedTouches.length; i++) {
        var touch = event.changedTouches[i];
        if (touch.target !== canvas) continue;
        var point = active.get(touch.identifier) || project(touch);
        var previous = input.touches.get(touch.identifier) || point;
        input.events.push([touch.identifier, phase, point[0], point[1],
          previous[0], previous[1], Math.round(performance.now())]);
      }
      input.touches = active;
    }

    var options = { passive: true, capture: true };
    canvas.addEventListener('touchstart', function (event) { record(event, 0); }, options);
    canvas.addEventListener('touchmove', function (event) { record(event, 1); }, options);
    canvas.addEventListener('touchend', function (event) { record(event, 2); }, options);
    canvas.addEventListener('touchcancel', function (event) { record(event, 3); }, options);
    window.addEventListener('blur', reset);
    window.addEventListener('pagehide', reset);
    window.addEventListener('resize', reset);
    document.addEventListener('visibilitychange', function () {
      if (document.hidden) reset();
    });
    return 1;
  },

  BombermanReadWebTouch: function (buffer, capacity) {
    var input = Module.bombermanWebTouch;
    if (!input) return 0;
    var events = input.events;
    input.events = [];
    input.touches.forEach(function (position, id) {
      events.push([id, 4, position[0], position[1], position[0], position[1], 0]);
    });
    var count = Math.min(events.length, capacity);
    for (var i = 0; i < count; i++) {
      HEAP32.set(events[i], (buffer >> 2) + 7 * i);
    }
    return count;
  }
});
