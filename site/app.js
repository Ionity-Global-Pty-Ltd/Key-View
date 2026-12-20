// Key-View by Ionity Global — tiny progressive enhancements (no dependencies, no tracking).
(function () {
  "use strict";

  var reduce = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;

  // ------------------------------------------------------------ Reveal on scroll
  var items = document.querySelectorAll(".reveal");
  if (!("IntersectionObserver" in window) || reduce) {
    items.forEach(function (el) { el.classList.add("in"); });
  } else {
    var observer = new IntersectionObserver(function (entries) {
      entries.forEach(function (entry) {
        if (!entry.isIntersecting) return;
        entry.target.classList.add("in");
        observer.unobserve(entry.target);
      });
    }, { rootMargin: "0px 0px -6% 0px", threshold: 0.06 });
    items.forEach(function (el, i) {
      el.style.transitionDelay = Math.min(i % 6, 5) * 55 + "ms";
      observer.observe(el);
    });
  }

  // ------------------------------------------------------------ Antigravity particle field (hero)
  var canvas = document.getElementById("field");
  if (!canvas) return;
  var ctx = canvas.getContext ? canvas.getContext("2d") : null;
  if (!ctx) return;

  var COLORS = ["#00d2ff", "#4f8cff", "#9b7bff", "#2ee6a6", "#ffb454", "#ff5c8a", "#9fe7ff"];
  var w = 0, h = 0, parts = [], raf = 0;

  function makeParticle(initial) {
    var vertical = Math.random() < 0.3;
    return {
      x: Math.random() * w,
      y: initial ? Math.random() * h : h + 12 + Math.random() * 30,
      len: 5 + Math.random() * 10,
      th: 1 + Math.random() * 1.2,
      color: COLORS[Math.floor(Math.random() * COLORS.length)],
      angle: vertical ? (Math.random() < 0.5 ? 0.12 : -0.12) : Math.PI / 2 + (Math.random() - 0.5) * 0.55,
      vx: (Math.random() - 0.4) * 0.16,
      vy: -(0.04 + Math.random() * 0.2),
      rot: (Math.random() - 0.5) * 0.0035,
      alpha: 0.22 + Math.random() * 0.5,
      tw: Math.random() * Math.PI * 2,
      tws: 0.009 + Math.random() * 0.018
    };
  }

  function resize() {
    var rect = canvas.parentElement.getBoundingClientRect();
    var dpr = Math.min(window.devicePixelRatio || 1, 2);
    w = Math.max(1, rect.width);
    h = Math.max(1, rect.height);
    canvas.width = Math.round(w * dpr);
    canvas.height = Math.round(h * dpr);
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    var count = Math.round(Math.max(40, Math.min(140, (w * h) / 13500)));
    parts = [];
    for (var i = 0; i < count; i++) parts.push(makeParticle(true));
  }

  function draw() {
    ctx.clearRect(0, 0, w, h);
    for (var i = 0; i < parts.length; i++) {
      var p = parts[i];
      if (!reduce) {
        p.x += p.vx;
        p.y += p.vy;
        p.angle += p.rot;
        p.tw += p.tws;
        if (p.y < -24) { p.y = h + 14; p.x = Math.random() * w; }
        if (p.x < -30) p.x = w + 20; else if (p.x > w + 30) p.x = -20;
      }
      var a = p.alpha * (0.62 + 0.38 * Math.sin(p.tw));
      if (a <= 0.02) continue;
      ctx.save();
      ctx.translate(p.x, p.y);
      ctx.rotate(p.angle);
      ctx.globalAlpha = a;
      ctx.strokeStyle = p.color;
      ctx.lineWidth = p.th;
      ctx.lineCap = "round";
      ctx.beginPath();
      ctx.moveTo(-p.len / 2, 0);
      ctx.lineTo(p.len / 2, 0);
      ctx.stroke();
      ctx.restore();
    }
  }

  function loop() {
    draw();
    raf = requestAnimationFrame(loop);
  }

  resize();
  draw();
  if (!reduce) raf = requestAnimationFrame(loop);

  var resizeTimer = 0;
  window.addEventListener("resize", function () {
    window.clearTimeout(resizeTimer);
    resizeTimer = window.setTimeout(function () {
      cancelAnimationFrame(raf);
      resize();
      draw();
      if (!reduce) raf = requestAnimationFrame(loop);
    }, 120);
  });

  // Pause the field when the hero scrolls out of view.
  if ("IntersectionObserver" in window && !reduce) {
    var hero = canvas.parentElement;
    new IntersectionObserver(function (entries) {
      entries.forEach(function (entry) {
        if (entry.isIntersecting) {
          if (!raf) raf = requestAnimationFrame(loop);
        } else {
          cancelAnimationFrame(raf);
          raf = 0;
        }
      });
    }, { threshold: 0.02 }).observe(hero);
  }
})();
