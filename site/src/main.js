import Lenis from "lenis";
import { reveal } from "../vendor/scroll-craft/effects";
import { startTour } from "./tour.js";

// Copy buttons
document.addEventListener("click", async (e) => {
  const button = e.target.closest("[data-copy], .share");
  if (!button) return;
  const value = button.dataset.copy ?? location.origin + location.pathname + button.getAttribute("href");
  if (button.matches(".share")) {
    e.preventDefault();
    history.replaceState(null, "", button.getAttribute("href"));
  }
  const label = button.textContent;
  try {
    await navigator.clipboard.writeText(value);
    button.textContent = "Copied";
  } catch {
    prompt("Copy this:", value); // Older browsers, or no permission.
  }
  setTimeout(() => { button.textContent = label; }, 1600);
});

// The phone menu closes after a choice, or a tap beside it
const menu = document.querySelector(".menu");
document.addEventListener("click", (e) => { if (menu.open && !e.target.closest(".menu summary")) menu.open = false; });
document.addEventListener("keydown", (e) => { if (e.key === "Escape") menu.open = false; });

// Filter
if (document.querySelector("#find")) {
  const groups = [...document.querySelectorAll(".group")];
  const tabs = [...document.querySelectorAll(".tabs button")];
  const [find, show, windows] = ["#find", "#show", "#windows"].map((id) => document.querySelector(id));
  const none = document.querySelector(".none");
  let area = "Gaming"; // Opening on one area keeps the page short.

  const shows = {
    "": () => true,
    recommended: (t) => t.preset === "Recommended",
    max: (t) => t.preset !== "Optional",
    none: (t) => t.cost === "None",
    laptop: (t) => t.cost !== "Battery",
  };
  const versions = { "": () => true, 10: (t) => t.build === "0", 11: (t) => t.build !== "0" };

  function filter() {
    const words = find.value.trim().toLowerCase().split(/\s+/).filter(Boolean);
    const everywhere = words.length > 0; // A search looks through every area.
    let shown = 0;
    for (const group of groups) {
      let inGroup = 0;
      for (const item of group.querySelectorAll(".tweak")) {
        const text = item.textContent.toLowerCase();
        const match = (everywhere || !area || group.dataset.area === area) && words.every((w) => text.includes(w))
          && shows[show.value](item.dataset) && versions[windows.value](item.dataset);
        item.hidden = !match;
        if (match) inGroup++;
      }
      group.hidden = inGroup === 0;
      shown += inGroup;
    }
    none.hidden = shown > 0;
    for (const tab of tabs) tab.setAttribute("aria-pressed", String(tab.dataset.area === (everywhere ? "" : area)));
  }
  for (const tab of tabs) tab.addEventListener("click", () => {
    area = tab.dataset.area;
    find.value = "";
    filter();
  });
  find.addEventListener("input", filter);
  for (const select of [show, windows]) select.addEventListener("change", () => {
    if (select.value) area = ""; // "Laptop-friendly" is a question about all of them.
    filter();
  });

  /** Opens the tweak that the address points to. */
  function openLinked() {
    const item = location.hash.startsWith("#tweak-") && document.getElementById(location.hash.slice(1));
    if (!item) return;
    area = item.closest(".group").dataset.area;
    find.value = show.value = windows.value = "";
    filter();
    item.querySelector("details").open = true;
    item.classList.add("linked");
    requestAnimationFrame(() => item.scrollIntoView({ block: "center", behavior: "instant" }));
  }
  filter();
  addEventListener("hashchange", openLinked);
  document.fonts.ready.then(openLinked);
}

// Motion. The page is complete without it, and the same condition is in the CSS.
const moving = matchMedia("(scripting: enabled) and (prefers-reduced-motion: no-preference)");
let stop = null;

function start() {
  // Eases the jumps of a mouse wheel. Touch keeps its native scrolling.
  const lenis = new Lenis({ lerp: 0.1, anchors: { offset: -72 }, autoRaf: true });
  const tour = document.querySelector(".tour");
  const endTour = tour ? startTour(tour) : () => {};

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
