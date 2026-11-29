mergeInto(LibraryManager.library, {
  BombermanResumeWebAudio: function () {
    if (typeof WEBAudio === 'undefined' || !WEBAudio.audioContext) {
      window.bombermanAudioContextState = 'missing';
      return 0;
    }

    var context = WEBAudio.audioContext;
    var lastPublishedState = null;
    var publishState = function () {
      window.bombermanAudioContextState = context.state;
      if (lastPublishedState !== context.state) {
        console.log('[BombermanAudio] AudioContext=' + context.state);
        lastPublishedState = context.state;
      }
    };
    try {
      var pending = context.resume();
      publishState();
      if (pending && pending.then) {
        pending.then(publishState).catch(function () {
          publishState();
        });
      }
    } catch (error) {
      publishState();
    }
    return context.state === 'running' ? 1 : 0;
  }
});
