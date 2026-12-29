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

  const on = (i) => 0.12 + i * 0.05;
  const off = (i) => 0.66 + i * 0.03;
  const step = (target, from, to, start, end, ease = "linear") => ({ target, from, to, start, end, ease });
  const knob = 1.25; // em, matches --travel in the CSS

  const travel = () => parseFloat(getComputedStyle(document.querySelector(".demo-app")).fontSize) * knob;
  function buildDemo() {
    const x = travel();
    const rows = [1, 2, 3, 4, 5, 6].flatMap((n, i) => [
      // The outer part turns on, the inner part turns off again. One element cannot do both.
      step(`.s${n} > .knob`, { x: 0 }, { x }, on(i), on(i) + 0.09, "cubicOut"),
      step(`.s${n} > .knob > b`, { x: 0 }, { x: -x }, off(i), off(i) + 0.08, "cubicOut"),
      step(`.s${n} > .fill`, { opacity: 0 }, { opacity: 1 }, on(i), on(i) + 0.07),
      step(`.s${n} > .fill > b`, { opacity: 1 }, { opacity: 0 }, off(i), off(i) + 0.07),
    ]);
    return scene(".demo", [
      ...rows,
      step(".c1", { opacity: 1, y: 0 }, { opacity: 0, y: -28 }, 0.1, 0.18),
      step(".c2", { opacity: 0, y: 28 }, { opacity: 1, y: 0 }, 0.18, 0.28, "cubicOut"),
      step(".c2 > div", { opacity: 1, y: 0 }, { opacity: 0, y: -28 }, 0.55, 0.63),
      step(".c3", { opacity: 0, y: 28 }, { opacity: 1, y: 0 }, 0.63, 0.73, "cubicOut"),
      step(".f1", { opacity: 1 }, { opacity: 0 }, 0.12, 0.16),
      step(".f2", { opacity: 0 }, { opacity: 1 }, 0.44, 0.49),
      step(".f2 > b", { opacity: 1 }, { opacity: 0 }, 0.66, 0.7),
      step(".f3", { opacity: 0 }, { opacity: 1 }, 0.87, 0.92),
    ], { start: 0, end: -1.25 }); // From the moment it pins until just before it lets go.
  }

  let endDemo = buildDemo();
  let width = innerWidth;
  const onResize = () => {
    if (innerWidth === width) return; // Phones fire this whenever the address bar moves.
    width = innerWidth;
    endDemo();
    endDemo = buildDemo();
  };
  addEventListener("resize", onResize);

  const endHero = scene(".hero", [step(".hero-app", { y: 0 }, { y: -90 }, 0, 1)], { start: 0, end: -1 });
  // Only things below the first screen, so nothing visible blinks out when the script starts.
  const below = [...document.querySelectorAll(".up")].filter((el) => el.getBoundingClientRect().top > innerHeight);
  const endReveal = below.length ? reveal(below, { distance: "32px", duration: 1000, ease: "quintOut", threshold: 0, rootMargin: "0px 0px -3% 0px" }) : () => {};

  stop = () => {
    removeEventListener("resize", onResize);
    endDemo(); endHero(); endReveal();
    for (const el of below) el.style.cssText = "";
    lenis.destroy();
    document.documentElement.classList.remove("motion");
    stop = null;
  };
}

const update = () => (still.matches ? stop?.() : stop ?? start());
still.addEventListener("change", update);
update();
