mergeInto(LibraryManager.library, {
  BombermanInitializeWebTouch: function () {
    var canvas = Module['canvas'];
    if (!canvas || !('ontouchstart' in window || navigator.maxTouchPoints > 0))
      return 0;
    if (Module.bombermanWebTouch) return 1;

    var input = { events: [], touches: new Map(), resync: false, overflow: false };
    Module.bombermanWebTouch = input;

    function discardEvents() {
      input.events.length = 0;
      input.resync = true;
    }

    function releaseTouches() {
      discardEvents();
      input.touches.clear();
    }

    function record(event, phase) {
      var active = new Map();
      for (var i = 0; i < event.touches.length; i++) {
        var touch = event.touches[i];
        if (touch.target !== canvas) continue;
        var position = [touch.clientX, touch.clientY];
        var previous = input.touches.get(touch.identifier);
        active.set(touch.identifier, { position: position, start: previous ? previous.start : position });
      }

      var time = Math.round(performance.now());
      for (var i = 0; i < event.changedTouches.length; i++) {
        var touch = event.changedTouches[i];
        if (touch.target !== canvas) continue;
        var contact = active.get(touch.identifier);
        var point = contact ? contact.position : [touch.clientX, touch.clientY];
        if (phase === 0 && contact) contact.start = point;
        if (input.overflow) continue;
        if (input.events.length >= 128) {
          discardEvents();
          input.overflow = true;
          continue;
        }
        var previous = input.touches.get(touch.identifier);
        input.events.push([touch.identifier, phase, point, previous ? previous.position : point, time]);
      }
      input.touches = active;
    }

    // Read the document's complete contact list even when another HTML element
    // receives the event. Only touches that began on the canvas enter the game.
    var options = { passive: true, capture: true };
    document.addEventListener('touchstart', function (event) { record(event, 0); }, options);
    document.addEventListener('touchmove', function (event) { record(event, 1); }, options);
    document.addEventListener('touchend', function (event) { record(event, 2); }, options);
    document.addEventListener('touchcancel', function (event) { record(event, 3); }, options);
    window.addEventListener('blur', releaseTouches);
    window.addEventListener('pagehide', releaseTouches);
    // Browser chrome can resize the canvas during a held drag. Keep physical
    // contacts and reproject them into the new viewport on the next read.
    window.addEventListener('resize', function () {
      if (input.touches.size || input.events.length) discardEvents();
    });
    document.addEventListener('visibilitychange', function () {
      if (document.hidden) releaseTouches();
    });
    return 1;
  },

  BombermanReadWebTouch: function (buffer, capacity, width, height) {
    var input = Module.bombermanWebTouch;
    if (!input || capacity < 1) return 0;
    if (!input.resync && input.events.length === 0 && input.touches.size === 0) return 0;

    var rect = Module['canvas'].getBoundingClientRect();
    if (!rect.width || !rect.height || width < 1 || height < 1) {
      input.events.length = 0;
      input.resync = true;
      return 0;
    }

    var scaleX = width / rect.width;
    var scaleY = height / rect.height;
    var offset = buffer >> 2;
    var count = 0;
    function write(id, phase, point, previous, time) {
      if (count >= capacity) return;
      var index = offset + count++ * 7;
      HEAP32[index] = id;
      HEAP32[index + 1] = phase;
      HEAP32[index + 2] = Math.round((point[0] - rect.left) * scaleX);
      HEAP32[index + 3] = Math.round((rect.bottom - point[1]) * scaleY);
      HEAP32[index + 4] = Math.round((previous[0] - rect.left) * scaleX);
      HEAP32[index + 5] = Math.round((rect.bottom - previous[1]) * scaleY);
      HEAP32[index + 6] = time;
    }

    var needsMoreSpace = input.events.length + input.touches.size + (input.resync ? 1 : 0) > capacity;
    if (input.resync || needsMoreSpace) {
      HEAP32.fill(0, offset, offset + 7);
      HEAP32[offset + 1] = 5;
      count = 1;
    }
    if (!needsMoreSpace) {
      for (var i = 0; i < input.events.length; i++) {
        var entry = input.events[i];
        write(entry[0], entry[1], entry[2], entry[3], entry[4]);
      }
    }
    input.events.length = 0;
    input.resync = false;
    input.overflow = false;

    var time = Math.round(performance.now());
    input.touches.forEach(function (contact, id) {
      write(id, 4, contact.position, contact.start, time);
    });
    return count;
  }
});
