mergeInto(LibraryManager.library, {
  BombermanSetWebSoundEnabled: function (enabled) {
    if (typeof window.bombermanSetWebSoundEnabled === 'function')
      window.bombermanSetWebSoundEnabled(enabled !== 0);
  },

  BombermanExposeWebAudio: function () {
    if (typeof WEBAudio === 'undefined' || !WEBAudio.audioContext) {
      window.bombermanAudioContextState = 'missing';
      return 0;
    }

    window.bombermanUnityAudioContext = WEBAudio.audioContext;
    window.bombermanAudioContextState = WEBAudio.audioContext.state;
    return 1;
  },

  BombermanResumeWebAudio: function () {
    if (typeof WEBAudio === 'undefined' || !WEBAudio.audioContext) {
      window.bombermanAudioContextState = 'missing';
      return 0;
    }

    var context = WEBAudio.audioContext;
    window.bombermanUnityAudioContext = context;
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
  },

  BombermanPlayWebEffect: function (effectId, volumeScale) {
    try {
      if (typeof window.bombermanPlayWebEffect !== 'function') return 0;
      return window.bombermanPlayWebEffect(effectId, volumeScale) ? 1 : 0;
    } catch (error) {
      return 0;
    }
  }
});
