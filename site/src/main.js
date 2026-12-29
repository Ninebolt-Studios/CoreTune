import Lenis from "lenis";
import { reveal } from "../vendor/scroll-craft/effects";
import { startTour } from "./tour.js";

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

// Motion. The page is complete without it, and the same condition is in the CSS.
const moving = matchMedia("(scripting: enabled) and (prefers-reduced-motion: no-preference)");
let stop = null;

function start() {
  // Eases the jumps of a mouse wheel. Touch keeps its native scrolling.
  const lenis = new Lenis({ lerp: 0.1, anchors: { offset: -16 }, autoRaf: true });
  const endTour = startTour(document.querySelector(".tour"));

  // Only things below the first screen, so nothing visible blinks out when the script starts.
  const below = [...document.querySelectorAll(".up")].filter((el) => el.getBoundingClientRect().top > innerHeight);
  const endReveal = below.length ? reveal(below, { distance: "24px", duration: 900, ease: "quintOut", threshold: 0, rootMargin: "0px 0px -3% 0px" }) : () => {};

  stop = () => {
    endTour();
    endReveal();
    for (const el of below) el.style.cssText = "";
    lenis.destroy();
    stop = null;
  };
}

const update = () => (moving.matches ? stop ?? start() : stop?.());
moving.addEventListener("change", update);
update();
