// Holds the Web build near a frame rate on displays faster than 60 Hz (2026-12-01).
// Unity cannot ask the browser for the display's refresh rate and assumes 60, so targetFrameRate 60
// still draws on every refresh of a 120 Hz screen. This measures the refresh interval with
// requestAnimationFrame and asks the main loop to draw on every Nth refresh, staying in step with
// the display: 120 Hz -> every 2nd (60 fps), 60 Hz -> every one, 144 Hz -> every 2nd (72 fps).
mergeInto(LibraryManager.library, {
  FrameRateCap_MatchDisplay__deps: ['emscripten_set_main_loop_timing'],
  FrameRateCap_MatchDisplay: function (fps) {
    var times = [];
    function sample(now) {
      times.push(now);
      if (times.length < 90) { requestAnimationFrame(sample); return; }
      var gaps = [];
      for (var i = 1; i < times.length; i++) gaps.push(times[i] - times[i - 1]);
      gaps.sort(function (a, b) { return a - b; });
      // The short gaps are the display's own interval; long ones are frames the page was busy.
      var hz = 1000 / gaps[Math.floor(gaps.length * 0.1)];
      var every = Math.max(1, Math.round(hz / fps));
      _emscripten_set_main_loop_timing(1 /* EM_TIMING_RAF */, every);
    }
    requestAnimationFrame(sample);
  }
});
