import Lenis from "lenis";
import { reveal, scene } from "../vendor/scroll-craft/effects";

const still = matchMedia("(prefers-reduced-motion: reduce)");

// Filter
{
  const groups = [...document.querySelectorAll(".group")];
  const tabs = [...document.querySelectorAll(".tabs button")];
  const find = document.querySelector("#find");
  const none = document.querySelector(".none");
  let area = "Gaming"; // Opening on one area keeps the page short.

  function filter() {
    const words = find.value.trim().toLowerCase().split(/\s+/).filter(Boolean);
    let shown = 0;
    for (const group of groups) {
      let inGroup = 0;
      for (const item of group.querySelectorAll(".tweak")) {
        const text = item.textContent.toLowerCase();
        const match = (words.length || !area || group.dataset.area === area) && words.every((w) => text.includes(w));
        item.hidden = !match;
        if (match) inGroup++;
      }
      group.hidden = inGroup === 0;
      shown += inGroup;
    }
    none.hidden = shown > 0;
    // A search looks through every area.
    for (const t of tabs) t.setAttribute("aria-pressed", String(t.dataset.area === (words.length ? "" : area)));
  }
  for (const tab of tabs) tab.addEventListener("click", () => {
    area = tab.dataset.area;
    find.value = "";
    filter();
  });
  find.addEventListener("input", filter);
  filter();
}

// Motion. The page is complete without it, so people who prefer less motion get the plain version.
let stop = null;

function start() {
  document.documentElement.classList.add("motion");

  // ScrollCraft follows the scroll position exactly, and a mouse wheel moves that in jumps.
  // Lenis eases the position itself, so everything tied to it glides. Touch keeps its native feel.
  const lenis = new Lenis({ lerp: 0.09, anchors: { offset: -16 }, autoRaf: true });

  const step = (target, from, to, start, end, ease = "linear") => ({ target, from, to, start, end, ease });
  // Where each part sits in the drawing, from 0 to 1.
  const parts = { gpu: [0.485, 0.545], net: [0.27, 0.62], cpu: [0.374, 0.303] };
  // Flying to a part: when it starts and ends. The parts light up as the camera arrives.
  const legs = [[0.02, 0.2], [0.29, 0.45], [0.51, 0.67], [0.75, 0.93]];
  const arrive = ([from, to], late = 0.6) => [from + (to - from) * late, to];

  function buildTour() {
    const size = document.querySelector(".pc").offsetWidth;
    const stage = document.querySelector(".stage");
    const whole = Math.min(stage.offsetWidth * 1.04, stage.offsetHeight * 0.94) / size;
    const close = Math.min(0.92, stage.offsetWidth * 1.45 / size);
    const at = ([x, y]) => ({ x: (0.5 - x) * size * close, y: (0.5 - y) * size * close });
    const [gpu, net, cpu] = [at(parts.gpu), at(parts.net), at(parts.cpu)];
    const move = (from, to) => ({ x: to.x - from.x, y: to.y - from.y });
    const home = { x: 0, y: 0 };
    const caption = (n, [showFrom, showTo], [hideFrom, hideTo]) => [
      // One element can only go one way, so the outer part comes in and the inner part goes out.
      step(`.c${n}`, { opacity: 0, y: 36 }, { opacity: 1, y: 0 }, showFrom, showTo, "cubicOut"),
      ...(hideFrom ? [step(`.c${n} > div`, { opacity: 1, y: 0 }, { opacity: 0, y: -36 }, hideFrom, hideTo)] : []),
    ];
    const smooth = (t) => t * t * (3 - 2 * t);
    return scene(".tour", [
      // Every leg moves its own wrapper, and the moves add up.
      step(".m1", home, move(home, gpu), ...legs[0], smooth),
      step(".m2", home, move(gpu, net), ...legs[1], smooth),
      step(".m3", home, move(net, cpu), ...legs[2], smooth),
      step(".m4", home, move(cpu, home), ...legs[3], smooth),
      step(".z1", { scale: whole }, { scale: close }, ...legs[0], smooth),
      step(".z2", { scale: 1 }, { scale: whole / close }, ...legs[3], smooth),
      step(".gpu", { opacity: 0 }, { opacity: 1 }, ...arrive(legs[0])),
      step(".net", { opacity: 0 }, { opacity: 1 }, ...arrive(legs[1], 0.4)),
      step(".cpu", { opacity: 0 }, { opacity: 1 }, ...arrive(legs[2])),
      step(".cpu > b", { opacity: 1 }, { opacity: 0 }, 0.93, 0.945),
      step(".net > b", { opacity: 1 }, { opacity: 0 }, 0.945, 0.96),
      step(".gpu > b", { opacity: 1 }, { opacity: 0 }, 0.96, 0.975),
      step(".c0", { opacity: 1, y: 0 }, { opacity: 0, y: -36 }, 0.03, 0.09),
      ...caption(1, [0.1, 0.18], [0.29, 0.34]),
      ...caption(2, [0.35, 0.43], [0.51, 0.56]),
      ...caption(3, [0.57, 0.65], [0.75, 0.8]),
      ...caption(4, [0.81, 0.9], []),
    ], { start: 0, end: -2.55 }); // From the top of the page until just before it lets go.
  }

  let endTour = buildTour();
  let width = innerWidth;
  const onResize = () => {
    if (innerWidth === width) return; // Phones fire this whenever the address bar moves.
    width = innerWidth;
    endTour();
    endTour = buildTour();
  };
  addEventListener("resize", onResize);

  // Only things below the first screen, so nothing visible blinks out when the script starts.
  const below = [...document.querySelectorAll(".up")].filter((el) => el.getBoundingClientRect().top > innerHeight);
  const endReveal = below.length ? reveal(below, { distance: "32px", duration: 1000, ease: "quintOut", threshold: 0, rootMargin: "0px 0px -3% 0px" }) : () => {};

  stop = () => {
    removeEventListener("resize", onResize);
    endTour(); endReveal();
    for (const el of below) el.style.cssText = "";
    lenis.destroy();
    document.documentElement.classList.remove("motion");
    stop = null;
  };
}

const update = () => (still.matches ? stop?.() : stop ?? start());
still.addEventListener("change", update);
update();
