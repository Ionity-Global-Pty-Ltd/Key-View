// Key-View by Ionity Global — particle field, 3D mouse-following tilt, first-party preference cookie & PWA registration.
(function () {
  "use strict";

  var reduce = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  var finePointer = window.matchMedia && window.matchMedia("(pointer: fine)").matches;

  // ------------------------------------------------------------ First-party preference cookie (POPIA-safe, no PII)
  function setPref(section) {
    try {
      document.cookie = "kv_pref=" + encodeURIComponent(section) + "; Max-Age=2592000; Path=/; SameSite=Lax; Secure";
    } catch (_) {}
  }
  document.querySelectorAll('a[href^="#"]').forEach(function (a) {
    a.addEventListener("click", function () {
      var id = a.getAttribute("href").slice(1);
      if (id) setPref(id);
    });
  });

  // ------------------------------------------------------------ PWA service worker
  if ("serviceWorker" in navigator) {
    window.addEventListener("load", function () {
      navigator.serviceWorker.register("sw.js").catch(function () {});
    });
  }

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
    }, { rootMargin: "0px 0px -5% 0px", threshold: 0.05 });
    items.forEach(function (el, i) {
      el.style.transitionDelay = Math.min(i % 6, 4) * 45 + "ms";
      observer.observe(el);
    });
  }

  // ------------------------------------------------------------ 3D Mouse-following tilt (hero stage + cards)
  if (!reduce && finePointer) {
    var hero = document.getElementById("top");
    var stage = document.getElementById("heroStage");
    var rings = document.getElementById("heroRings");
    if (hero && stage) {
      hero.addEventListener("pointermove", function (e) {
        var r = hero.getBoundingClientRect();
        var nx = ((e.clientX - r.left) / r.width - 0.5) * 2;
        var ny = ((e.clientY - r.top) / r.height - 0.5) * 2;
        stage.style.transform = "rotateX(" + (-ny * 4.5).toFixed(2) + "deg) rotateY(" + (nx * 5.5).toFixed(2) + "deg)";
        if (rings) rings.style.transform = "translate(calc(-50% + " + (-nx * 18).toFixed(1) + "px), calc(-50% + " + (-ny * 14).toFixed(1) + "px))";
      }, { passive: true });
      hero.addEventListener("pointerleave", function () {
        stage.style.transform = "";
        if (rings) rings.style.transform = "";
      });
    }

    document.querySelectorAll(".tilt-3d").forEach(function (card) {
      card.addEventListener("pointermove", function (e) {
        var r = card.getBoundingClientRect();
        var px = (e.clientX - r.left) / r.width;
        var py = (e.clientY - r.top) / r.height;
        var rx = (0.5 - py) * 7;
        var ry = (px - 0.5) * 7;
        card.style.setProperty("--gx", (px * 100).toFixed(1) + "%");
        card.style.setProperty("--gy", (py * 100).toFixed(1) + "%");
        card.style.transform = "perspective(900px) rotateX(" + rx.toFixed(2) + "deg) rotateY(" + ry.toFixed(2) + "deg) translateY(-2px)";
      }, { passive: true });
      card.addEventListener("pointerleave", function () {
        card.style.transform = "";
      });
    });
  }

  // ------------------------------------------------------------ Antigravity particle field
  var canvas = document.getElementById("field");
  if (!canvas || !canvas.getContext) return;
  var ctx = canvas.getContext("2d");
  if (!ctx) return;

  var COLORS = ["#00d2ff", "#4f8cff", "#9b7bff", "#2ee6a6", "#ffb454", "#ff5c8a", "#9fe7ff"];
  var w = 0, h = 0, parts = [], raf = 0;

  function makeParticle(initial) {
    var vertical = Math.random() < 0.3;
    return {
      x: Math.random() * w,
      y: initial ? Math.random() * h : h + 12 + Math.random() * 28,
      len: 5 + Math.random() * 9,
      th: 1 + Math.random() * 1.1,
      color: COLORS[Math.floor(Math.random() * COLORS.length)],
      angle: vertical ? (Math.random() < 0.5 ? 0.12 : -0.12) : Math.PI / 2 + (Math.random() - 0.5) * 0.5,
      vx: (Math.random() - 0.4) * 0.15,
      vy: -(0.04 + Math.random() * 0.18),
      rot: (Math.random() - 0.5) * 0.003,
      alpha: 0.22 + Math.random() * 0.45,
      tw: Math.random() * Math.PI * 2,
      tws: 0.009 + Math.random() * 0.016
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
    var count = Math.round(Math.max(32, Math.min(120, (w * h) / 14500)));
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

  function loop() { draw(); raf = requestAnimationFrame(loop); }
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

  if ("IntersectionObserver" in window && !reduce) {
    new IntersectionObserver(function (entries) {
      entries.forEach(function (entry) {
        if (entry.isIntersecting) { if (!raf) raf = requestAnimationFrame(loop); }
        else { cancelAnimationFrame(raf); raf = 0; }
      });
    }, { threshold: 0.02 }).observe(canvas.parentElement);
  }
})();
