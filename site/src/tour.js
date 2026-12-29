import { easings } from "../vendor/scroll-craft/easing";

// The flight through the PC. One camera moves one picture, and it glides towards the scroll position
// instead of copying it. That stays smooth with a mouse wheel, a finger, and a phone that saves power.

const clamp = (v, min = 0, max = 1) => Math.min(max, Math.max(min, v));
const mix = (a, b, t) => a + (b - a) * t;
const smooth = (t) => t * t * t * (t * (6 * t - 15) + 10);
const during = (p, [from, to]) => clamp((p - from) / (to - from));

// Where things are in the drawing, from 0 to 1.
const TOP = 0.06, BOTTOM = 0.96, LEFT = 0.04;
const PARTS = { gpu: [0.485, 0.545], net: [0.25, 0.61], cpu: [0.374, 0.303] };

// When the camera flies to each stop, and when each text is on screen.
const LEGS = [[0.02, 0.2], [0.29, 0.45], [0.52, 0.68], [0.77, 0.94]];
const TEXTS = [[null, [0.02, 0.08]], [[0.09, 0.17], [0.29, 0.34]], [[0.35, 0.43], [0.52, 0.57]], [[0.58, 0.66], [0.77, 0.82]], [[0.83, 0.91], null]];
const LIGHTS = { gpu: [[0.12, 0.19], [0.965, 0.98]], net: [[0.36, 0.44], [0.95, 0.965]], cpu: [[0.61, 0.67], [0.935, 0.95]] };

export function startTour(tour) {
  const pin = tour.querySelector(".pin");
  const pc = tour.querySelector(".pc");
  const texts = [...tour.querySelectorAll(".cap")];
  const lights = Object.keys(LIGHTS).map((name) => [pc.querySelector(`.${name}`), LIGHTS[name]]);
  let stops = [], size = 1, start = 0, length = 1, width = 0;
  let now = -1, last = 0, frame = 0;

  /** Finds the free space beside or below each text, and places the camera there. */
  function layout() {
    width = innerWidth;
    const w = pin.offsetWidth, h = pin.offsetHeight;
    const stacked = getComputedStyle(pin).getPropertyValue("--stacked").trim() === "1";
    const spaces = texts.map((el) => {
      if (stacked) {
        const top = el.offsetTop + el.offsetHeight + 26;
        return { x: 0, y: top, w, h: Math.max(h - top, 120) };
      }
      const left = w * 0.46;
      const words = Math.max(...[...el.children].map((c) => c.getBoundingClientRect().width));
      return { x: left, y: 0, w: w - left, h, free: el.getBoundingClientRect().left + words + 24 };
    });
    const whole = (s, fill) => {
      const fits = Math.min(s.w * 1.02, (s.h * 0.94) / (BOTTOM - TOP));
      // On a short phone the first picture may run off the bottom, which looks better than a tiny one.
      const zoom = fill ? Math.max(fits, Math.min(s.w * 0.94, 460)) : fits;
      const y = stacked ? s.y - TOP * zoom + Math.max(0, (s.h - (BOTTOM - TOP) * zoom) / 2) : s.y + (s.h - (TOP + BOTTOM) * zoom) / 2;
      return { zoom, x: s.x + (s.w - zoom) / 2, y };
    };
    if (!stacked) { // The menu is above the first picture.
      const menu = document.querySelector(".top").offsetHeight + 6;
      spaces[0].y += menu;
      spaces[0].h -= menu;
    }
    const near = Object.values(PARTS).map(([, y], i) => (spaces[i + 1].h * 0.7) / (y - TOP));
    const close = stacked ? Math.min(w * 1.65, ...near) : Math.min(1500, Math.max(spaces[1].w * 1.45, h * 1.2));
    const part = ([px, py], s) => ({
      zoom: close,
      // Beside the text, the antennas stay clear of it.
      x: Math.max(s.x + s.w / 2 - px * close, stacked ? -Infinity : s.free - LEFT * close),
      // Stacked, the top of the case stays below the text, whatever the screen height is.
      y: stacked ? s.y - TOP * close : s.y + s.h / 2 - py * close,
    });
    stops = [whole(spaces[0], stacked), part(PARTS.gpu, spaces[1]), part(PARTS.net, spaces[2]), part(PARTS.cpu, spaces[3]), whole(spaces[4], false)];

    // Drawn at the largest size it is ever shown, so it is always sharp and never bigger than needed.
    size = Math.ceil(Math.max(...stops.map((s) => s.zoom)));
    pc.style.width = `${size}px`;
    start = tour.getBoundingClientRect().top + scrollY;
    length = Math.max(1, tour.offsetHeight - h);
    now = -1;
    wake();
  }

  const goal = () => clamp((scrollY - start) / (length * 0.96));

  function draw(p) {
    let leg = LEGS.findIndex(([, to]) => p < to);
    if (leg < 0) leg = LEGS.length - 1;
    const t = smooth(during(p, LEGS[leg])), a = stops[leg], b = stops[leg + 1];
    const zoom = mix(a.zoom, b.zoom, t);
    // Move in step with the zoom, so the camera flies straight to the part instead of swinging past it.
    const along = Math.abs(b.zoom - a.zoom) > 1 ? (1 / a.zoom - 1 / zoom) / (1 / a.zoom - 1 / b.zoom) : t;
    const centre = (s) => [(viewX - s.x) / s.zoom, (viewY - s.y) / s.zoom];
    const viewX = pin.offsetWidth / 2, viewY = pin.offsetHeight / 2;
    const [ax, ay] = centre(a), [bx, by] = centre(b);
    const x = viewX - mix(ax, bx, along) * zoom, y = viewY - mix(ay, by, along) * zoom;
    pc.style.transform = `translate3d(${x.toFixed(2)}px, ${y.toFixed(2)}px, 0) scale(${(zoom / size).toFixed(5)})`;

    texts.forEach((el, i) => {
      const [show, hide] = TEXTS[i];
      const shown = show ? easings.cubicOut(during(p, show)) : 1, gone = hide ? during(p, hide) : 0;
      const opacity = shown * (1 - gone);
      el.style.opacity = opacity.toFixed(3);
      el.style.visibility = opacity < 0.01 ? "hidden" : "visible";
      el.style.transform = `translate3d(0, ${((1 - shown) * 28 - gone * 28).toFixed(2)}px, 0)`;
    });
    for (const [el, [on, off]] of lights) el.style.opacity = (during(p, on) * (1 - during(p, off))).toFixed(3);
  }

  const glide = matchMedia("(pointer: coarse)").matches ? 110 : 55; // Milliseconds. A mouse wheel is already eased by Lenis.

  function tick(time) {
    const target = goal();
    const passed = Math.min(64, time - last || 16);
    last = time;
    now = now < 0 ? target : target + (now - target) * Math.exp(-passed / glide);
    if (Math.abs(now - target) < 0.00005) now = target;
    draw(now);
    frame = now === target ? 0 : requestAnimationFrame(tick);
  }
  function wake() {
    if (frame) return;
    last = 0;
    frame = requestAnimationFrame(tick);
  }
  const onResize = () => { if (innerWidth !== width) layout(); }; // Phones also report every move of the address bar.

  layout();
  pc.classList.add("ready");
  document.fonts?.ready.then(() => frame !== null && layout()); // The text can change height with its real font.
  addEventListener("scroll", wake, { passive: true });
  addEventListener("resize", onResize);

  return () => {
    cancelAnimationFrame(frame);
    frame = null;
    removeEventListener("scroll", wake);
    removeEventListener("resize", onResize);
    for (const el of [pc, ...texts, ...lights.map(([light]) => light)]) for (const p of ["transform", "opacity", "visibility", "width"]) el.style.removeProperty(p);
    pc.classList.remove("ready");
  };
}
