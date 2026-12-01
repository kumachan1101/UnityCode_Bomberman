#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

public static class ResponsiveWebGLPostprocessor
{
    public const string Marker = "Bomberman responsive mobile canvas";
    public const string PublicReleaseDate = "2026-12-01";
    public const string PublicVersion = "1.10.2";
    public static readonly string[] BrowserAudioFileNames =
    {
        "bomb_place_soft.wav",
        "item_collect_soft.wav",
        "explosion_soft.wav"
    };

    [PostProcessBuild(1000)]
    public static void OnPostprocessBuild(BuildTarget target, string outputPath)
    {
        if (target != BuildTarget.WebGL) return;

        string indexPath = Path.Combine(outputPath, "index.html");
        string stylePath = Path.Combine(outputPath, "TemplateData", "style.css");
        if (!File.Exists(indexPath) || !File.Exists(stylePath))
            throw new FileNotFoundException("The WebGL template output is incomplete.");

        File.WriteAllText(indexPath, MakeIndexResponsive(File.ReadAllText(indexPath)));
        File.WriteAllText(stylePath, MakeStyleResponsive(File.ReadAllText(stylePath)));
        CopyBrowserAudioAssets(outputPath);
        Debug.Log("[ResponsiveWebGLPostprocessor] Added mobile resize, orientation and safe-area handling.");
    }

    private static void CopyBrowserAudioAssets(string outputPath)
    {
        string sourceDirectory = Path.Combine(Application.dataPath, "Scripts",
            "Resources", "Audio");
        string destinationDirectory = Path.Combine(outputPath, "Audio");
        Directory.CreateDirectory(destinationDirectory);
        foreach (string fileName in BrowserAudioFileNames)
        {
            string source = Path.Combine(sourceDirectory, fileName);
            if (!File.Exists(source))
                throw new FileNotFoundException("Browser audio asset is missing.", source);
            File.Copy(source, Path.Combine(destinationDirectory, fileName), true);
        }
    }

    public static string MakeIndexResponsive(string html)
    {
        if (string.IsNullOrEmpty(html))
            throw new ArgumentException("WebGL index.html is empty.", nameof(html));
        if (html.Contains(Marker)) return html;

        html = html.Replace("\r\n", "\n");
        const string charset = "    <meta charset=\"utf-8\">";
        string viewport = charset + "\n" +
            "    <meta name=\"viewport\" content=\"width=device-width, height=device-height, initial-scale=1.0, user-scalable=no, viewport-fit=cover\">";
        RequireContains(html, charset, "charset meta tag");
        html = html.Replace(charset, viewport);

        const string oldCondition =
            "      if (/iPhone|iPad|iPod|Android/i.test(navigator.userAgent)) {";
        const string helpers = @"      // Bomberman responsive mobile canvas
      // Resume Unity's own Web Audio context directly inside the trusted browser
      // event. A SendMessage round-trip is too late for Safari/iOS and some Android
      // browsers, even though Unity may still report SOUND ON.
      var bombermanAudioStartRequested = false;
      var bombermanWebEffectFiles = {
        0: 'Audio/bomb_place_soft.wav',
        1: 'Audio/bomb_place_soft.wav',
        2: 'Audio/item_collect_soft.wav',
        3: 'Audio/explosion_soft.wav'
      };
      var bombermanWebEffectBuffers = {};
      var bombermanWebEffectLoadPromise = null;
      var bombermanEffectAudioContext = null;
      var bombermanBrowserReadyRequested = false;
      var bombermanBrowserReadyPlayed = false;
      var bombermanWebEffectLastPlayed = {};
      var bombermanWebEffectPlayCount = {};

      function getBombermanEffectContext(createIfMissing) {
        if (!bombermanEffectAudioContext && createIfMissing) {
          var AudioContextClass = window.AudioContext || window.webkitAudioContext;
          if (AudioContextClass) bombermanEffectAudioContext = new AudioContextClass();
        }
        return bombermanEffectAudioContext || window.bombermanUnityAudioContext || null;
      }

      function decodeBombermanAudio(context, data) {
        return new Promise(function(resolve, reject) {
          var settled = false;
          var succeed = function(buffer) {
            if (settled) return;
            settled = true;
            resolve(buffer);
          };
          var fail = function(error) {
            if (settled) return;
            settled = true;
            reject(error);
          };
          var pending = context.decodeAudioData(data.slice(0), succeed, fail);
          if (pending && pending.then) pending.then(succeed).catch(fail);
        });
      }

      window.bombermanPlayWebEffect = function(effectId, volumeScale) {
        var context = getBombermanEffectContext(false);
        var buffer = bombermanWebEffectBuffers[effectId];
        if (!context || context.state !== 'running' || !buffer) return false;
        try {
          var now = context.currentTime;
          if (bombermanWebEffectLastPlayed[effectId] &&
              now - bombermanWebEffectLastPlayed[effectId] < 0.045) return true;
          bombermanWebEffectLastPlayed[effectId] = now;
          var source = context.createBufferSource();
          var gain = context.createGain();
          var compressor = context.createDynamicsCompressor();
          source.buffer = buffer;
          source.playbackRate.value = effectId === 1 ? 0.72 :
            effectId === 3 ? 0.94 : 1;
          var boost = effectId === 3 ? 1.85 : effectId === 0 ? 1.55 :
            effectId === 2 ? 1.4 : 1.25;
          gain.gain.value = Math.max(0, Math.min(2.2, (volumeScale || 1) * boost));
          compressor.threshold.value = -18;
          compressor.knee.value = 12;
          compressor.ratio.value = 4;
          compressor.attack.value = 0.003;
          compressor.release.value = 0.24;
          source.connect(gain);
          gain.connect(compressor);
          compressor.connect(context.destination);
          source.start(0);
          bombermanWebEffectPlayCount[effectId] =
            (bombermanWebEffectPlayCount[effectId] || 0) + 1;
          if (bombermanWebEffectPlayCount[effectId] <= 3) {
            console.log('[BombermanAudio] effect=' + effectId +
              ' played gain=' + gain.gain.value.toFixed(2));
          }
          return true;
        } catch (error) {
          return false;
        }
      };

      function playBombermanBrowserReady() {
        if (!bombermanBrowserReadyRequested || bombermanBrowserReadyPlayed) return;
        if (window.bombermanPlayWebEffect(2, 1)) {
          bombermanBrowserReadyPlayed = true;
          console.log('[BombermanAudio] Browser WAV ready and audible');
        }
      }

      function loadBombermanWebEffects(playReady) {
        bombermanBrowserReadyRequested =
          bombermanBrowserReadyRequested || !!playReady;
        var context = getBombermanEffectContext(true);
        if (!context) return;
        if (!bombermanWebEffectLoadPromise) {
          bombermanWebEffectLoadPromise = Promise.all(
            Object.keys(bombermanWebEffectFiles).map(function(key) {
              return fetch(bombermanWebEffectFiles[key])
                .then(function(response) {
                  if (!response.ok) throw new Error('audio HTTP ' + response.status);
                  return response.arrayBuffer();
                })
                .then(function(data) { return decodeBombermanAudio(context, data); })
                .then(function(buffer) { bombermanWebEffectBuffers[key] = buffer; });
            })
          ).then(function() {
            console.log('[BombermanAudio] Browser WAV effects loaded');
            playBombermanBrowserReady();
          }).catch(function(error) {
            console.warn('[BombermanAudio] Browser WAV load failed: ' + error);
          });
        } else {
          bombermanWebEffectLoadPromise.then(playBombermanBrowserReady);
        }
      }

      function notifyBombermanAudio(methodName) {
        try {
          if (bombermanUnityInstance) {
            bombermanUnityInstance.SendMessage('SoundManager', methodName);
          }
        } catch (error) {
          // The Unity instance may still be loading; the next input retries.
        }
      }

      function showBombermanAudioReady() {
        var button = document.querySelector('#audio-unlock-button');
        if (button) {
          button.textContent = '🔊 音声 ON';
          button.classList.add('audio-ready');
          window.setTimeout(function() { button.classList.add('audio-hidden'); }, 1100);
        }
      }

      function resumeBombermanWebAudio(event) {
        var trustedStart = !!event;
        if (trustedStart) {
          bombermanAudioStartRequested = true;
          notifyBombermanAudio('EnableAudioFromBrowserButton');
        }
        var unityContext = window.bombermanUnityAudioContext || null;
        var context = getBombermanEffectContext(!!event);
        if (!context && !unityContext) {
          notifyBombermanAudio('UnlockAudioFromBrowserGesture');
          return;
        }
        loadBombermanWebEffects(trustedStart);

        var confirmReady = function() {
          window.bombermanAudioContextState = context.state;
          if (context.state === 'running') {
            if (bombermanAudioStartRequested) showBombermanAudioReady();
            playBombermanBrowserReady();
            notifyBombermanAudio('ConfirmBrowserAudioRunning');
          }
        };

        try {
          // A one-sample silent source is required by older iOS WebKit versions.
          var buffer = context.createBuffer(1, 1, context.sampleRate || 44100);
          var source = context.createBufferSource();
          source.buffer = buffer;
          source.connect(context.destination);
          source.start(0);

          var pending = context && context.resume ? context.resume() : null;
          if (unityContext && unityContext !== context && unityContext.resume) {
            unityContext.resume().catch(function() {});
          }
          notifyBombermanAudio('UnlockAudioFromBrowserGesture');
          if (pending && pending.then) {
            pending.then(confirmReady).catch(function() {
              window.bombermanAudioContextState = context.state;
            });
          } else {
            confirmReady();
          }
        } catch (error) {
          window.bombermanAudioContextState = context.state;
        }
      }

      window.addEventListener('pointerdown', resumeBombermanWebAudio, true);
      window.addEventListener('keydown', resumeBombermanWebAudio, true);
      window.addEventListener('touchstart', resumeBombermanWebAudio,
        { capture: true, passive: true });
      document.addEventListener('visibilitychange', function() {
        if (!document.hidden) resumeBombermanWebAudio();
      });

      function isMobileDevice() {
        return /iPhone|iPad|iPod|Android/i.test(navigator.userAgent) ||
          (navigator.maxTouchPoints > 0 && window.matchMedia('(pointer: coarse)').matches);
      }

      function resizeMobileCanvas() {
        var viewport = window.visualViewport;
        var width = Math.max(1, Math.round(viewport ? viewport.width : window.innerWidth));
        var height = Math.max(1, Math.round(viewport ? viewport.height : window.innerHeight));
        container.style.left = Math.round(viewport ? viewport.offsetLeft : 0) + 'px';
        container.style.top = Math.round(viewport ? viewport.offsetTop : 0) + 'px';
        container.style.width = width + 'px';
        container.style.height = height + 'px';
        canvas.style.width = '100%';
        canvas.style.height = '100%';
      }

      function scheduleMobileCanvasResize() {
        window.requestAnimationFrame(resizeMobileCanvas);
        window.setTimeout(resizeMobileCanvas, 250);
      }

      if (isMobileDevice()) {";
        RequireContains(html, oldCondition, "mobile device condition");
        html = html.Replace(oldCondition, helpers);

        const string dynamicViewport = @"
        var meta = document.createElement('meta');
        meta.name = 'viewport';
        meta.content = 'width=device-width, height=device-height, initial-scale=1.0, user-scalable=no, shrink-to-fit=yes';
        document.getElementsByTagName('head')[0].appendChild(meta);";
        RequireContains(html, dynamicViewport, "generated mobile viewport block");
        html = html.Replace(dynamicViewport, string.Empty);

        const string oneTimeSize = @"        canvas.style.width = window.innerWidth + 'px';
        canvas.style.height = window.innerHeight + 'px';";
        const string responsiveSize = @"        resizeMobileCanvas();
        window.addEventListener('resize', scheduleMobileCanvasResize, { passive: true });
        window.addEventListener('orientationchange', scheduleMobileCanvasResize, { passive: true });
        if (window.visualViewport) {
          window.visualViewport.addEventListener('resize', scheduleMobileCanvasResize, { passive: true });
          window.visualViewport.addEventListener('scroll', scheduleMobileCanvasResize, { passive: true });
        }";
        RequireContains(html, oneTimeSize, "generated one-time mobile canvas size");
        html = html.Replace(oneTimeSize, responsiveSize);

        html = html.Replace(
            "\n        unityShowBanner('WebGL builds are not supported on mobile devices.');",
            string.Empty);

        const string warningBannerDeclaration =
            "      var warningBanner = document.querySelector(\"#unity-warning\");";
        if (html.Contains(warningBannerDeclaration))
        {
            html = html.Replace(warningBannerDeclaration,
                warningBannerDeclaration + "\n      var bombermanUnityInstance = null;");
        }

        const string instanceReady = "        }).then((unityInstance) => {";
        if (html.Contains(instanceReady))
        {
            html = html.Replace(instanceReady, instanceReady +
                "\n          bombermanUnityInstance = unityInstance;");
        }

        const string bodyClose = "</body>";
        string publicInfo =
            "    <div id=\"release-info\" aria-label=\"公開情報\">" +
            "公開日: " + PublicReleaseDate + " / v" + PublicVersion + "</div>\n" +
            "    <button id=\"audio-unlock-button\" type=\"button\">" +
            "🔊 タップして音声を開始</button>\n" +
            "    <script>(function(){var f=document.querySelector('#unity-footer');" +
            "var r=document.querySelector('#release-info');if(f&&r)f.appendChild(r);})();</script>\n" +
            bodyClose;
        RequireContains(html, bodyClose, "body closing tag");
        html = html.Replace(bodyClose, publicInfo);
        return html;
    }

    public static string MakeStyleResponsive(string css)
    {
        if (string.IsNullOrEmpty(css))
            throw new ArgumentException("WebGL style.css is empty.", nameof(css));
        if (css.Contains(Marker)) return css;

        return css.TrimEnd() + @"

/* Bomberman responsive mobile canvas */
html, body { width: 100%; height: 100%; overflow: hidden; background: #231F20; }
#unity-container.unity-mobile {
  position: fixed;
  box-sizing: border-box;
  margin: 0;
  padding-top: env(safe-area-inset-top, 0px);
  padding-right: env(safe-area-inset-right, 0px);
  padding-bottom: env(safe-area-inset-bottom, 0px);
  padding-left: env(safe-area-inset-left, 0px);
}
.unity-mobile #unity-canvas {
  display: block;
  width: 100% !important;
  height: 100% !important;
  touch-action: none;
}
#release-info {
  position: absolute;
  z-index: 20;
  top: 50%;
  right: 58px;
  transform: translateY(-50%);
  padding: 4px 8px;
  border: 1px solid rgba(255,255,255,.28);
  border-radius: 7px;
  background: rgba(16,18,22,.86);
  color: #fff;
  font: 700 12px/1.2 sans-serif;
  text-align: right;
  pointer-events: none;
}
#audio-unlock-button {
  position: fixed;
  z-index: 25;
  left: 50%;
  top: max(12px, env(safe-area-inset-top, 0px));
  transform: translateX(-50%);
  min-width: 220px;
  min-height: 48px;
  padding: 8px 18px;
  border: 2px solid #ffd74a;
  border-radius: 24px;
  background: rgba(18,20,24,.94);
  color: #fff;
  font: 800 16px/1 sans-serif;
  cursor: pointer;
  transition: opacity .25s ease, transform .25s ease;
}
#audio-unlock-button.audio-ready { border-color: #46e38c; }
#audio-unlock-button.audio-hidden {
  opacity: 0;
  pointer-events: none;
  transform: translate(-50%, -12px);
}
@media (max-width: 700px) {
  #release-info { display: none; }
  #audio-unlock-button { min-width: 196px; min-height: 44px; font-size: 14px; }
}
";
    }

    private static void RequireContains(string value, string expected, string description)
    {
        if (!value.Contains(expected))
            throw new InvalidOperationException(
                "Unity WebGL template changed; could not find " + description + ".");
    }
}
#endif
