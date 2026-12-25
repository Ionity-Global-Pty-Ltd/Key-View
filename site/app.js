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

  // ------------------------------------------------------------ Aether / Neuralia faded portal backdrop (adapted from ionity aether_neuralia_pure_backdrop.html)
  (function initAetherPortal() {
    var ac = document.getElementById("aether-backdrop");
    if (!ac || !ac.getContext || reduce) return;
    var actx = ac.getContext("2d");
    if (!actx) return;

    var st = { w: 0, h: 0, dpr: 1, t: 0, formation: 0, mx: 0, my: 0, tx: 0, ty: 0, active: false, waves: [] };
    var NODES = 520;
    var GOLD = Math.PI * (3 - Math.sqrt(5));
    var PAL = [[0, 240, 255], [139, 92, 246], [99, 102, 241], [236, 72, 153]];
    var nodes = [];
    for (var i = 0; i < NODES; i++) {
      var frac = i / NODES;
      var phi = Math.acos(1 - 2 * frac);
      var theta = GOLD * i;
      var sx = Math.sin(phi) * Math.cos(theta);
      var sy = Math.sin(phi) * Math.sin(theta);
      var sz = Math.cos(phi);
      var u = ((i % 32) / 32) * Math.PI * 2;
      var v = (Math.floor(i / 32) / 16) * Math.PI * 2;
      nodes.push({
        x: sx, y: sy, z: sz, sx: sx, sy: sy, sz: sz, u: u, v: v,
        phase: Math.random() * Math.PI * 2,
        size: 0.7 + Math.random() * 1.5,
        color: PAL[i % PAL.length],
        isHub: i % 10 === 0,
        px: 0, py: 0, alpha: 0
      });
    }

    function resize() {
      var r = ac.parentElement.getBoundingClientRect();
      st.dpr = Math.min(window.devicePixelRatio || 1, 2);
      st.w = Math.max(1, r.width);
      st.h = Math.max(1, r.height);
      ac.width = Math.floor(st.w * st.dpr);
      ac.height = Math.floor(st.h * st.dpr);
      actx.setTransform(st.dpr, 0, 0, st.dpr, 0, 0);
      if (!st.tx) { st.tx = st.mx = st.w * 0.5; st.ty = st.my = st.h * 0.5; }
    }

    function emit(x, y) {
      st.waves.push({ x: x, y: y, r: 8, max: Math.max(st.w, st.h) * 0.85, s: 0.85 });
      if (st.waves.length > 4) st.waves.shift();
    }

    window.addEventListener("pointermove", function (e) {
      var r = ac.getBoundingClientRect();
      st.tx = e.clientX - r.left;
      st.ty = e.clientY - r.top;
      st.active = true;
    }, { passive: true });
    window.addEventListener("pointerdown", function (e) {
      if (e.target && e.target.closest && e.target.closest("a,button")) return;
      var r = ac.getBoundingClientRect();
      emit(e.clientX - r.left, e.clientY - r.top);
    }, { passive: true });

    resize();
    window.addEventListener("resize", function () { resize(); });

    var last = performance.now();
    var rafA = 0;
    function frame(now) {
      var dt = Math.min((now - last) / 1000, 0.05);
      last = now;
      st.t += dt;
      var t = st.t, w = st.w, h = st.h, cx = w * 0.5, cy = h * 0.5;
      var minDim = Math.min(w, h), scale = minDim * 0.36, fov = minDim * 0.95;

      st.mx += (st.tx - st.mx) * 0.06;
      st.my += (st.ty - st.my) * 0.06;
      actx.clearRect(0, 0, w, h);

      // Faded neural light blooms
      actx.globalCompositeOperation = "screen";
      var blooms = [
        [30, 27, 115, 0.16, 0.72, 0.11, 0.08, 0],
        [0, 225, 255, 0.06, 0.50, 0.14, 0.12, 1.9],
        [139, 92, 246, 0.09, 0.60, 0.09, 0.13, 3.7],
        [236, 72, 153, 0.04, 0.45, 0.12, 0.09, 5.1]
      ];
      var maxDim = Math.max(w, h);
      for (var bi = 0; bi < blooms.length; bi++) {
        var bn = blooms[bi];
        var bx = w * (0.5 + 0.28 * Math.sin(t * bn[5] + bn[7]));
        var by = h * (0.5 + 0.26 * Math.cos(t * bn[6] + bn[7] * 1.3));
        var br = maxDim * bn[4];
        var bg = actx.createRadialGradient(bx, by, 0, bx, by, br);
        bg.addColorStop(0, "rgba(" + bn[0] + "," + bn[1] + "," + bn[2] + "," + bn[3] + ")");
        bg.addColorStop(1, "rgba(3,5,10,0)");
        actx.fillStyle = bg;
        actx.fillRect(0, 0, w, h);
      }

      var nmx = (st.mx - cx) / (cx || 1), nmy = (st.my - cy) / (cy || 1);
      var rotY = t * 0.12 + nmx * 0.40, rotX = Math.sin(t * 0.1) * 0.2 + nmy * 0.30;
      var cosY = Math.cos(rotY), sinY = Math.sin(rotY), cosX = Math.cos(rotX), sinX = Math.sin(rotX);

      for (var s = st.waves.length - 1; s >= 0; s--) {
        var sw = st.waves[s];
        sw.r += dt * minDim * 0.75;
        sw.s = Math.max(0, 1 - sw.r / sw.max);
        if (sw.s <= 0.02) st.waves.splice(s, 1);
      }

      actx.globalCompositeOperation = "lighter";
      var morph = Math.min(1, dt * 3);
      var hubs = [];
      for (var i = 0; i < NODES; i++) {
        var n = nodes[i];
        var breathe = 1 + 0.11 * Math.sin(t * 1.05 + n.phase + n.sy * 2.4);
        var tx = n.sx * breathe, ty = n.sy * breathe, tz = n.sz * breathe;
        if (st.formation === 1) {
          var R = 0.84, rt = 0.34 * (1 + 0.22 * Math.sin(n.u * 3 + t * 1.2));
          var uf = n.u + t * 0.2, vf = n.v + Math.sin(n.u * 2 - t * 0.8) * 0.4;
          tx = (R + rt * Math.cos(vf)) * Math.cos(uf);
          ty = (R + rt * Math.cos(vf)) * Math.sin(uf) * 0.72;
          tz = rt * Math.sin(vf) * 1.4;
        }
        n.x += (tx - n.x) * morph; n.y += (ty - n.y) * morph; n.z += (tz - n.z) * morph;
        var wx = n.x * scale, wy = n.y * scale, wz = n.z * scale;
        var x1 = wx * cosY - wz * sinY, z1 = wz * cosY + wx * sinY;
        var y2 = wy * cosX - z1 * sinX, z2 = z1 * cosX + wy * sinX;
        var depth = fov / (fov + z2 + minDim * 0.52);
        if (depth <= 0.08) continue;
        var px = cx + x1 * depth, py = cy + y2 * depth;
        if (st.active) {
          var dx = px - st.mx, dy = py - st.my, d2 = dx * dx + dy * dy, fr = 150;
          if (d2 < fr * fr && d2 > 1) {
            var d = Math.sqrt(d2), f = 1 - d / fr;
            px += (dx / d) * f * 12 - (dy / d) * f * 10;
            py += (dy / d) * f * 12 + (dx / d) * f * 10;
          }
        }
        var boost = 0;
        for (var wv = 0; wv < st.waves.length; wv++) {
          var wave = st.waves[wv], wdx = px - wave.x, wdy = py - wave.y, wd = Math.sqrt(wdx * wdx + wdy * wdy);
          var band = Math.abs(wd - wave.r);
          if (band < 60) boost = Math.max(boost, (1 - band / 60) * wave.s);
        }
        var alpha = Math.min(0.82, Math.max(0.06, (depth - 0.34) * 0.95) + boost * 0.4);
        n.px = px; n.py = py; n.alpha = alpha;
        var cr = Math.max(0.55, n.size * depth * (1 + boost));
        var c = n.color;
        actx.fillStyle = "rgba(" + c[0] + "," + c[1] + "," + c[2] + "," + alpha.toFixed(3) + ")";
        actx.beginPath();
        actx.arc(px, py, cr, 0, Math.PI * 2);
        actx.fill();
        if (n.isHub && depth > 0.66 && hubs.length < 56) hubs.push(n);
      }

      actx.lineWidth = 0.7;
      var maxL = 105, maxLSq = maxL * maxL;
      for (var a = 0; a < hubs.length; a++) {
        var ha = hubs[a];
        for (var b = a + 1; b < hubs.length; b++) {
          var hb = hubs[b], ldx = ha.px - hb.px, ldy = ha.py - hb.py, lsq = ldx * ldx + ldy * ldy;
          if (lsq < maxLSq) {
            var la = (1 - Math.sqrt(lsq) / maxL) * 0.18 * Math.min(ha.alpha, hb.alpha);
            actx.strokeStyle = "rgba(0,232,255," + la.toFixed(3) + ")";
            actx.beginPath();
            actx.moveTo(ha.px, ha.py);
            actx.lineTo(hb.px, hb.py);
            actx.stroke();
          }
        }
      }
      for (var q = 0; q < st.waves.length; q++) {
        var wv2 = st.waves[q];
        actx.strokeStyle = "rgba(0,240,255," + (wv2.s * 0.2).toFixed(3) + ")";
        actx.lineWidth = 1.2;
        actx.beginPath();
        actx.arc(wv2.x, wv2.y, wv2.r, 0, Math.PI * 2);
        actx.stroke();
      }
      rafA = requestAnimationFrame(frame);
    }
    rafA = requestAnimationFrame(frame);
    if ("IntersectionObserver" in window) {
      new IntersectionObserver(function (entries) {
        entries.forEach(function (entry) {
          if (entry.isIntersecting) { if (!rafA) { last = performance.now(); rafA = requestAnimationFrame(frame); } }
          else { cancelAnimationFrame(rafA); rafA = 0; }
        });
      }, { threshold: 0.02 }).observe(ac.parentElement);
    }
  })();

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
