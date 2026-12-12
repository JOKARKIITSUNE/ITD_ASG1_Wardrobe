// Gen-AI generated code (Claude, Anthropic). References: REFERENCES.md
import { initializeApp } from "https://www.gstatic.com/firebasejs/10.12.2/firebase-app.js";
import {
  getAuth, onAuthStateChanged, signInWithEmailAndPassword, signOut, sendPasswordResetEmail
} from "https://www.gstatic.com/firebasejs/10.12.2/firebase-auth.js";
import {
  getDatabase, ref, onValue, get, set, remove, push, update, query, orderByChild, limitToLast
} from "https://www.gstatic.com/firebasejs/10.12.2/firebase-database.js";
import { firebaseConfig } from "./firebase-config.js";

const app = initializeApp(firebaseConfig);
const auth = getAuth(app);
const db = getDatabase(app);

// ---------- Game data the panel needs to know about ----------
const SCENES = ["School", "Gym", "Beach", "Park", "Street", "City", "Office", "Restaurant", "Stage", "Party", "Mountain", "Field"];
const FOODS = ["Strawberry", "Cookie", "Milk", "Onigiri", "Boba", "Cake"];
// The 9 clothing types the game has (same as CloudSave.Garments)
const GARMENTS = [
  ["Tee", "T-shirt", "Top", "Casual, Light"], ["LongSleeve", "Long sleeve", "Top", "Casual, Warm"],
  ["Jeans", "Jeans", "Bottom", "Casual"], ["Shorts", "Shorts", "Bottom", "Light, Sporty"], ["Skirt", "Skirt", "Bottom", "Formal, Light"],
  ["Hoodie", "Hoodie", "Outer", "Warm, Casual"], ["Jacket", "Jacket", "Outer", "Formal, Warm"],
  ["Sneakers", "Sneakers", "Shoes", "Casual, Sporty"], ["Boots", "Boots", "Shoes", "Warm, Formal"]
];
const LEVEL_STEPS = [0, 100, 250, 450, 700];   // same as CloudSave.LevelSteps
const levelFor = (sp) => LEVEL_STEPS.reduce((lv, step, i) => (sp >= step ? i + 1 : lv), 1);
const STATS = ["hunger", "happiness", "comfort", "confidence", "freshness"];
const hexOf = (c) => { const h = String(c || "").replace("#", ""); return /^[0-9a-fA-F]{6}$/.test(h) ? h : "DDDDDD"; };
const HUNGER_PER_HOUR = 12;   // same as CloudSave.HungerPerHour in the game

// ---------- State ----------
let occasions = {};
let users = {};
let prevUserJson = {};
let openPlayer = null;
let editingId = null;     // null = new event
let listeners = [];

const $ = (id) => document.getElementById(id);

// ---------- Small helpers ----------
function esc(text) {
  return String(text ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
}
function toast(message, isError = false) {
  const t = document.createElement("div");
  t.className = "toast" + (isError ? " error" : "");
  t.textContent = message;
  $("toasts").appendChild(t);
  setTimeout(() => t.remove(), 3200);
}
function setStatus(el, message, kind = "") {
  el.textContent = message;
  el.className = "status" + (kind ? " " + kind : "");
}
function timeAgo(ms) {
  if (!ms) return "never";
  const s = Math.max(0, (Date.now() - ms) / 1000);
  if (s < 60) return "just now";
  if (s < 3600) return Math.floor(s / 60) + " min ago";
  if (s < 86400) return Math.floor(s / 3600) + " h ago";
  return Math.floor(s / 86400) + " d ago";
}
function friendlyError(error) {
  const code = error?.code || "";
  if (code.includes("invalid-credential") || code.includes("wrong-password") || code.includes("user-not-found"))
    return "That email and password don't match.";
  if (code.includes("invalid-email")) return "That doesn't look like an email address.";
  if (code.includes("missing-password")) return "Type your password first.";
  if (code.includes("too-many-requests")) return "Too many tries. Wait a minute, then try again.";
  if (code.includes("network-request-failed")) return "Can't reach the closet. Check your internet connection.";
  if (code.includes("permission-denied") || String(error?.message).includes("PERMISSION_DENIED"))
    return "This account isn't allowed to do that.";
  return "Something went wrong. Please try again.";
}
function sceneLayers(scene) {
  const s = SCENES.includes(scene) ? scene : "School";
  return `<img class="pixel" src="img/scenes/Sky_Midday.png" alt="">
          <img class="pixel" src="img/scenes/${s}_Far.png" alt="">
          <img class="pixel" src="img/scenes/${s}_Ground.png" alt="">
          <img class="pixel" src="img/scenes/${s}_Front.png" alt="">`;
}
function playerName(u) {
  const n = u?.profile?.playerName;
  return n && n.trim() ? n : "Guest";
}
function currentWeek(u) {
  const weeks = Object.values(u?.progress || {});
  weeks.sort((a, b) => (b.updatedAtUtcMs || 0) - (a.updatedAtUtcMs || 0));
  return weeks[0] || null;
}
function lastActive(u) {
  const w = currentWeek(u);
  return Math.max(u?.buddy?.updatedAtUtcMs || 0, u?.profile?.updatedAtUtcMs || 0, w?.updatedAtUtcMs || 0);
}
// Hunger keeps dropping in real time, so estimate it for right now (the game does the same)
function hungerNow(u) {
  const b = u?.buddy;
  if (!b) return null;
  const hours = b.updatedAtUtcMs ? (Date.now() - b.updatedAtUtcMs) / 3600000 : 0;
  return Math.max(0, Math.min(100, (b.hunger ?? 100) - hours * HUNGER_PER_HOUR));
}
function meter(value) {
  if (value == null) return "<span class='muted'>-</span>";
  const v = Math.round(value);
  return `<div class="meter ${v < 30 ? "low" : ""}"><i style="width:${v}%"></i></div>`;
}
function meterCell(value) {
  if (value == null) return "<span class='muted'>-</span>";
  return `<div class="meter-cell">${meter(value)}<span>${Math.round(value)}</span></div>`;
}
const RARITY_BADGE = { rare: "warn", uncommon: "info", common: "" };
const CHEVRON = `<td class="chev"><svg><use href="#i-chevron"/></svg></td>`;
const emptyRow = (cols, text) => `<tr><td colspan="${cols}" class="empty">${text}</td></tr>`;
const emptyBlock = (text) => `<p class="empty">${text}</p>`;
const badge = (text, kind = "") => `<span class="badge ${kind}">${esc(text)}</span>`;
// A need (0-100) turns red when low; a count (max given) never does
function meterRow(label, value, max = null) {
  const pct = value == null ? 0 : Math.max(0, Math.min(100, (value / (max || 100)) * 100));
  const low = max == null && value != null && value < 30;
  return `<div class="meter-row"><span>${esc(label)}</span><div class="meter ${low ? "low" : ""}"><i style="width:${pct}%"></i></div><span class="v">${value == null ? "-" : Math.round(value)}</span></div>`;
}

// ---------- Views ----------
function show(view) {
  $("bootView").hidden = view !== "boot";
  $("loginView").hidden = view !== "login";
  $("appView").hidden = view !== "app";
}

document.querySelectorAll(".tab").forEach((tab) => {
  tab.addEventListener("click", () => {
    document.querySelectorAll(".tab").forEach((t) => t.classList.toggle("active", t === tab));
    document.querySelectorAll(".tab-page").forEach((p) => (p.hidden = p.id !== "tab-" + tab.dataset.tab));
  });
});

// ---------- Log in ----------
$("loginForm").addEventListener("submit", async (e) => {
  e.preventDefault();
  const email = $("loginEmail").value.trim();
  const password = $("loginPassword").value;
  if (!email || !password) return setStatus($("loginStatus"), "Type your email and password.", "error");
  $("loginButton").disabled = true;
  setStatus($("loginStatus"), "Logging in...");
  try {
    await signInWithEmailAndPassword(auth, email, password);
    // onAuthStateChanged takes it from here
  } catch (err) {
    setStatus($("loginStatus"), friendlyError(err), "error");
  }
  $("loginButton").disabled = false;
});

$("forgotButton").addEventListener("click", async () => {
  const email = $("loginEmail").value.trim();
  if (!email) return setStatus($("loginStatus"), "Type your email above first, then tap Forgot password.", "error");
  try {
    await sendPasswordResetEmail(auth, email);
    setStatus($("loginStatus"), "If that account exists, a reset link is on its way.", "ok");
  } catch (err) {
    setStatus($("loginStatus"), friendlyError(err), "error");
  }
});

$("signOutButton").addEventListener("click", () => signOut(auth));

onAuthStateChanged(auth, async (user) => {
  stopListening();
  if (!user) {
    show("login");
    return;
  }
  // Only accounts listed under /admins/{uid} may use the panel
  let isAdmin = false;
  try {
    isAdmin = (await get(ref(db, "admins/" + user.uid))).val() === true;
  } catch (err) {
    isAdmin = false;
  }
  if (!isAdmin) {
    await signOut(auth);
    show("login");
    setStatus($("loginStatus"), "This account isn't an admin. Ask the team to add it under /admins in the database.", "error");
    return;
  }
  $("adminEmail").textContent = user.email || "";
  setStatus($("loginStatus"), "");
  $("loginPassword").value = "";
  show("app");
  startListening();
});

// ---------- Live data ----------
function startListening() {
  listeners.push(onValue(ref(db, ".info/connected"), (snap) => {
    const live = snap.val() === true;
    $("liveDot").textContent = live ? "Live" : "Offline";
    $("liveDot").classList.toggle("off", !live);
  }));

  listeners.push(onValue(ref(db, "occasions"), (snap) => {
    occasions = snap.val() || {};
    renderOccasions();
    renderStats();
  }, (err) => toast(friendlyError(err), true)));

  listeners.push(onValue(ref(db, "users"), (snap) => {
    users = snap.val() || {};
    renderPlayers();
    renderGiftForm();
    renderGiftLog();
    renderStats();
    if (openPlayer) renderDrawer(openPlayer);
  }, (err) => {
    $("playerRows").innerHTML = emptyRow(9, esc(friendlyError(err)));
  }));

  // Leaderboards use database queries (indexed in database.rules.json)
  listeners.push(onValue(query(ref(db, "users"), orderByChild("buddy/stylePoints"), limitToLast(5)), (snap) => {
    renderBoard("topStylists", snap, (u) => (u.buddy?.stylePoints || 0) + " SP");
  }));
  listeners.push(onValue(query(ref(db, "users"), orderByChild("buddy/fetchBest"), limitToLast(5)), (snap) => {
    renderBoard("topFetch", snap, (u) => (u.buddy?.fetchBest || 0) + " pts");
  }));
}

function stopListening() {
  listeners.forEach((off) => off());
  listeners = [];
  occasions = {};
  users = {};
  prevUserJson = {};
  closeDrawer();
}

// ---------- Events (occasions) ----------
function renderOccasions() {
  const grid = $("occasionGrid");
  const search = $("occasionSearch").value.trim().toLowerCase();
  const filter = $("occasionFilter").value;
  const list = Object.entries(occasions)
    .map(([id, o]) => ({ id, ...o }))
    .filter((o) => filter === "all" || (filter === "active" ? o.active !== false : o.active === false))
    .filter((o) => !search || (o.title || "").toLowerCase().includes(search) || o.id.includes(search))
    .sort((a, b) => (a.title || a.id).localeCompare(b.title || b.id));

  if (!list.length) {
    grid.innerHTML = emptyRow(8, Object.keys(occasions).length ? "No events match this filter." : "No events yet. Create one with New event.");
    return;
  }
  grid.innerHTML = list.map((o) => `
    <tr data-id="${esc(o.id)}" class="${o.active === false ? "off" : ""}">
      <td><div class="cell-main"><div class="thumb">${sceneLayers(o.scene)}</div>
        <div><div class="cell-title">${esc(o.title || o.id)}</div><div class="sub">${esc(o.id)}</div></div></div></td>
      <td>${esc(o.scene || "School")}</td>
      <td><div class="tags">${(o.requirements || []).map((r) => `<span class="tag">${esc(r)}</span>`).join("") || "<span class='muted'>None</span>"}</div></td>
      <td class="num">${o.coins ?? 0}</td>
      <td class="num">${o.stylePoints ?? 0}</td>
      <td>${badge(o.rarity || "common", RARITY_BADGE[o.rarity] || "")}</td>
      <td>${o.active === false ? badge("Off") : badge("Active", "good")}</td>
      ${CHEVRON}
    </tr>`).join("");
}
$("occasionSearch").addEventListener("input", renderOccasions);
$("occasionFilter").addEventListener("change", renderOccasions);
$("occasionGrid").addEventListener("click", (e) => {
  const row = e.target.closest("tr[data-id]");
  if (row) openEditor(row.dataset.id);
});
$("newOccasionButton").addEventListener("click", () => openEditor(null));

const form = $("occasionForm");
const dialog = $("occasionDialog");
form.scene.innerHTML = SCENES.map((s) => `<option>${s}</option>`).join("");

function knownTags() {
  const tags = new Set(["Casual", "Formal", "Sporty", "Outer", "Light", "Warm", "Waterproof", "Top", "Bottom", "Shoes"]);
  Object.values(occasions).forEach((o) => {
    (o.requirements || []).forEach((t) => tags.add(t));
    (o.twists || []).forEach((t) => t.tag && tags.add(t.tag));
  });
  return [...tags].sort();
}

function updatePreview() {
  const s = SCENES.includes(form.scene.value) ? form.scene.value : "School";
  document.querySelectorAll("#scenePreview .layer").forEach((img) => (img.src = `img/scenes/${s}_${img.dataset.layer}.png`));
}
form.scene.addEventListener("change", updatePreview);

function addTwistRow(t = {}) {
  const node = $("twistTemplate").content.firstElementChild.cloneNode(true);
  node.querySelectorAll("[data-f]").forEach((el) => {
    const v = t[el.dataset.f];
    el.value = v ?? (el.dataset.f === "amount" ? 10 : el.dataset.f === "stat" ? "comfort" : "");
  });
  node.querySelector("[data-remove]").addEventListener("click", () => node.remove());
  $("twistList").appendChild(node);
}
$("addTwistButton").addEventListener("click", () => addTwistRow());

function openEditor(id) {
  editingId = id;
  const o = id ? occasions[id] : {
    title: "", story: "", requirements: [], coins: 10, stylePoints: 30, rarity: "common", weight: 10, active: true,
    happiness: 0, comfort: 0, confidence: 0, freshness: 0, morning: "", evening: "", twists: [], scene: "City"
  };
  $("occasionDialogTitle").textContent = id ? "Edit event" : "New event";
  $("tagList").innerHTML = knownTags().map((t) => `<option value="${esc(t)}">`).join("");
  form.title.value = o.title || "";
  form.cardId.value = id || "";
  form.cardId.readOnly = !!id;
  form.story.value = o.story || "";
  form.scene.value = SCENES.includes(o.scene) ? o.scene : "School";
  form.rarity.value = o.rarity || "common";
  form.weight.value = o.weight ?? 10;
  form.active.checked = o.active !== false;
  form.requirements.value = (o.requirements || []).join(", ");
  ["coins", "stylePoints", "happiness", "comfort", "confidence", "freshness"].forEach((k) => (form[k].value = o[k] ?? 0));
  form.morning.value = o.morning || "";
  form.evening.value = o.evening || "";
  $("twistList").innerHTML = "";
  (o.twists || []).forEach(addTwistRow);
  $("deleteOccasionButton").hidden = !id;
  setStatus($("occasionStatus"), "");
  updatePreview();
  dialog.showModal();
}

// New events get an id from their title, e.g. "Pool Party" -> pool_party
form.title.addEventListener("input", () => {
  if (!editingId) form.cardId.value = form.title.value.toLowerCase().trim().replace(/[^a-z0-9]+/g, "_").replace(/^_|_$/g, "");
});

dialog.querySelectorAll("[data-close]").forEach((b) => b.addEventListener("click", () => dialog.close()));

form.addEventListener("submit", async (e) => {
  e.preventDefault();
  const id = form.cardId.value.trim();
  const title = form.title.value.trim();
  if (!title) return setStatus($("occasionStatus"), "Give the event a title.", "error");
  if (!/^[a-z0-9_]+$/.test(id)) return setStatus($("occasionStatus"), "The event id can only use a-z, 0-9 and _.", "error");
  if (!editingId && occasions[id]) return setStatus($("occasionStatus"), "An event with that id already exists.", "error");

  const num = (k, lo, hi) => Math.max(lo, Math.min(hi, parseInt(form[k].value, 10) || 0));
  const twists = [...$("twistList").children].map((row) => {
    const t = {};
    row.querySelectorAll("[data-f]").forEach((el) => (t[el.dataset.f] = el.dataset.f === "amount" ? (parseInt(el.value, 10) || 0) : el.value.trim()));
    return t;
  }).filter((t) => t.text);

  const original = editingId ? occasions[editingId] : {};
  const data = {
    ...original,          // keeps any fields the panel doesn't edit (e.g. day)
    cardId: id,
    title,
    story: form.story.value.trim(),
    scene: form.scene.value,
    rarity: form.rarity.value,
    weight: num("weight", 0, 100),
    active: form.active.checked,
    requirements: form.requirements.value.split(",").map((s) => s.trim()).filter(Boolean),
    coins: num("coins", 0, 500),
    stylePoints: num("stylePoints", 0, 500),
    happiness: num("happiness", -50, 50),
    comfort: num("comfort", -50, 50),
    confidence: num("confidence", -50, 50),
    freshness: num("freshness", -50, 50),
    morning: form.morning.value.trim(),
    evening: form.evening.value.trim(),
    twists
  };

  $("saveOccasionButton").disabled = true;
  setStatus($("occasionStatus"), "Saving...");
  try {
    await set(ref(db, "occasions/" + id), data);
    dialog.close();
    toast(`Saved "${title}". It's live in the game.`);
  } catch (err) {
    setStatus($("occasionStatus"), friendlyError(err), "error");
  }
  $("saveOccasionButton").disabled = false;
});

$("deleteOccasionButton").addEventListener("click", async () => {
  if (!editingId) return;
  const title = occasions[editingId]?.title || editingId;
  if (!confirm(`Delete "${title}"? Players won't be able to roll it any more. Tip: untick Active to hide it instead.`)) return;
  try {
    await remove(ref(db, "occasions/" + editingId));
    dialog.close();
    toast(`"${title}" deleted.`);
  } catch (err) {
    setStatus($("occasionStatus"), friendlyError(err), "error");
  }
});

// ---------- Players ----------
function renderPlayers() {
  const rows = $("playerRows");
  const search = $("playerSearch").value.trim().toLowerCase();
  const sort = $("playerSort").value;
  let list = Object.entries(users).map(([uid, u]) => ({ uid, u }));
  if (search) list = list.filter(({ u }) => playerName(u).toLowerCase().includes(search) || (u.profile?.buddyName || "").toLowerCase().includes(search));
  const by = {
    recent: (a, b) => lastActive(b.u) - lastActive(a.u),
    level: (a, b) => (b.u.buddy?.stylePoints || 0) - (a.u.buddy?.stylePoints || 0),
    coins: (a, b) => (b.u.buddy?.coins || 0) - (a.u.buddy?.coins || 0),
    hungry: (a, b) => (hungerNow(a.u) ?? 100) - (hungerNow(b.u) ?? 100)
  };
  list.sort(by[sort]);

  if (!list.length) {
    rows.innerHTML = emptyRow(9, Object.keys(users).length ? "No players match this filter." : "No players yet.");
    return;
  }
  rows.innerHTML = list.map(({ uid, u }) => {
    const json = JSON.stringify(u);
    const changed = prevUserJson[uid] && prevUserJson[uid] !== json;
    prevUserJson[uid] = json;
    const w = currentWeek(u);
    return `<tr data-uid="${esc(uid)}" class="${changed ? "flash" : ""}">
      <td><div class="cell-title">${esc(playerName(u))}</div><div class="sub">${esc(u.profile?.buddyName || "No buddy yet")}</div></td>
      <td class="num">${u.buddy?.level ?? "-"}</td>
      <td class="num">${u.buddy?.coins ?? "-"}</td>
      <td class="num">${u.buddy?.stylePoints ?? "-"}</td>
      <td>${meterCell(hungerNow(u))}</td>
      <td>${meterCell(u.buddy?.happiness)}</td>
      <td>${w ? (w.completed ? badge("Complete", "good") : badge(`Day ${w.day} of 5`, "info")) : badge("Not started")}</td>
      <td class="muted">${timeAgo(lastActive(u))}</td>
      ${CHEVRON}
    </tr>`;
  }).join("");
}
$("playerSearch").addEventListener("input", renderPlayers);
$("playerSort").addEventListener("change", renderPlayers);
$("playerRows").addEventListener("click", (e) => {
  const row = e.target.closest("tr[data-uid]");
  if (row) renderDrawer(row.dataset.uid);
});

function renderDrawer(uid) {
  const u = users[uid];
  if (!u) return closeDrawer();
  openPlayer = uid;
  $("playerDrawer").hidden = false;
  $("drawerShade").hidden = false;
  $("drawerTitle").textContent = playerName(u);
  const b = u.buddy || {};
  const w = currentWeek(u);
  const wardrobe = Object.values(u.wardrobe || {}).sort((a, b2) => (b2.timesWorn || 0) - (a.timesWorn || 0));
  const food = (u.inventory?.food || []).filter((f) => f.count > 0);
  const purchases = Object.values(u.purchases || {}).sort((a, b2) => (b2.createdAtUtcMs || 0) - (a.createdAtUtcMs || 0)).slice(0, 8);
  const section = (title, body) => `<section class="section"><h3>${title}</h3>${body}</section>`;

  $("drawerBody").innerHTML =
    section("Summary", `
      <dl class="kv">
        <dt>Buddy</dt><dd>${esc(u.profile?.buddyName || "Not opened yet")}</dd>
        <dt>Level</dt><dd>${b.level ?? 1} (${b.stylePoints ?? 0} style points)</dd>
        <dt>Coins</dt><dd>${b.coins ?? 0}</dd>
        <dt>Fetch best</dt><dd>${b.fetchBest ?? 0}</dd>
        <dt>Last active</dt><dd>${timeAgo(lastActive(u))}</dd>
        <dt>Account ID</dt><dd class="muted">${esc(uid)}</dd>
      </dl>
      <div class="actions">
        <button class="btn primary" id="drawerEdit">Edit player</button>
        <button class="btn" id="drawerClothing"><svg><use href="#i-plus"/></svg>Give clothing</button>
        <button class="btn" id="drawerGift"><svg><use href="#i-gift"/></svg>Send a gift</button>
      </div>`) +
    section("Needs", `<div class="meter-list">
      ${meterRow("Hunger (now)", hungerNow(u))}
      ${meterRow("Happiness", b.happiness)}
      ${meterRow("Comfort", b.comfort)}
      ${meterRow("Confidence", b.confidence)}
      ${meterRow("Freshness", b.freshness)}</div>`) +
    section("This week", w ? `
      <dl class="kv">
        <dt>Progress</dt><dd>${w.completed ? badge("Complete", "good") : badge(`Day ${w.day} of 5`, "info")}</dd>
        <dt>Stars</dt><dd class="stars">${(w.dayStars || []).map((s) => "★".repeat(s) + "☆".repeat(3 - s)).join("  ") || "<span class='muted'>None yet</span>"}</dd>
        <dt>Events</dt><dd>${(w.dayEvents || []).map((id) => esc(occasions[id]?.title || id)).join(", ") || "<span class='muted'>None yet</span>"}</dd>
      </dl>` : emptyBlock("Hasn't started a week yet.")) +
    section("Snacks", (food.length ? `<div class="tags">${food.map((f) => `<span class="tag"><img class="pixel" src="img/icons/Icon_Food_${esc(f.id)}.png" alt="">${esc(f.id)} × ${f.count}</span>`).join("")}</div>` : emptyBlock("No snacks.")) +
      (purchases.length ? `<p class="sub">Recent purchases: ${purchases.map((p) => `${esc(p.itemId)} (${p.price})`).join(", ")}</p>` : "")) +
    section(`Wardrobe (${wardrobe.length})`, wardrobe.length ? `
      <table class="table compact">
        <thead><tr><th>Item</th><th>Slot</th><th>Tags</th><th class="num">Worn</th><th></th></tr></thead>
        <tbody>${wardrobe.map((g) => `
        <tr>
          <td><div class="cell-main" style="min-width:0;gap:8px"><span class="swatch" style="background:#${hexOf(g.colorHex)}"></span>${esc(g.name || g.template || "Item")}${g.colourCaptured ? " " + badge("Snapped") : ""}</div></td>
          <td class="muted">${esc(g.slot || "")}</td>
          <td><div class="tags">${(g.tags || []).map((t) => `<span class="tag">${esc(t)}</span>`).join("")}</div></td>
          <td class="num">${g.timesWorn || 0}</td>
          <td class="act">${g.colourCaptured && g.itemId !== g.template ? `<button class="icon-btn" data-remove-item="${esc(g.itemId)}" data-name="${esc(g.name || "item")}" title="Remove" aria-label="Remove ${esc(g.name || "item")}"><svg><use href="#i-x"/></svg></button>` : ""}</td>
        </tr>`).join("")}</tbody>
      </table>` : emptyBlock("No clothes yet."));
  $("drawerEdit").addEventListener("click", () => openEditPlayer(uid));
  $("drawerClothing").addEventListener("click", () => openGiveClothing(uid));
  $("drawerBody").querySelectorAll("[data-remove-item]").forEach((btn) => btn.addEventListener("click", async () => {
    if (!confirm(`Take "${btn.dataset.name}" out of ${playerName(u)}'s wardrobe?`)) return;
    try {
      await sendToInbox([uid], { type: "remove_clothing", itemId: btn.dataset.removeItem, name: btn.dataset.name });
      toast(`Sent. "${btn.dataset.name}" is removed when their game is open.`);
    } catch (err) {
      toast(friendlyError(err), true);
    }
  }));
  $("drawerGift").addEventListener("click", () => {
    closeDrawer();
    document.querySelector('.tab[data-tab="gifts"]').click();
    $("giftPlayer").value = uid;
  });
}
function closeDrawer() {
  openPlayer = null;
  $("playerDrawer").hidden = true;
  $("drawerShade").hidden = true;
}
$("closeDrawer").addEventListener("click", closeDrawer);
$("drawerShade").addEventListener("click", closeDrawer);
document.addEventListener("keydown", (e) => { if (e.key === "Escape") closeDrawer(); });

// ---------- Gifts ----------
$("giftFood").innerHTML = FOODS.map((f) => `<option>${f}</option>`).join("");

function renderGiftForm() {
  const select = $("giftPlayer");
  const keep = select.value;
  const list = Object.entries(users).sort((a, b) => playerName(a[1]).localeCompare(playerName(b[1])));
  select.innerHTML = `<option value="">Choose a player...</option><option value="*">Everyone (${list.length})</option>` +
    list.map(([uid, u]) => `<option value="${esc(uid)}">${esc(playerName(u))}${u.profile?.buddyName ? " · " + esc(u.profile.buddyName) : ""}</option>`).join("");
  if ([...select.options].some((o) => o.value === keep)) select.value = keep;
}

function updateGiftPreview() {
  const food = $("giftType").value === "food";
  $("giftFoodLabel").hidden = !food;
  const n = parseInt($("giftAmount").value, 10) || 0;
  $("giftPreviewIcon").src = food ? `img/icons/Icon_Food_${$("giftFood").value}.png` : "img/icons/Icon_Coin.png";
  $("giftPreviewText").textContent = food ? `${n} × ${$("giftFood").value}` : `${n} coins`;
}
["giftType", "giftFood", "giftAmount"].forEach((id) => $(id).addEventListener("input", updateGiftPreview));

$("giftForm").addEventListener("submit", async (e) => {
  e.preventDefault();
  const target = $("giftPlayer").value;
  const amount = parseInt($("giftAmount").value, 10);
  if (!target) return setStatus($("giftStatus"), "Choose who gets the gift.", "error");
  if (!(amount >= 1 && amount <= 500)) return setStatus($("giftStatus"), "The amount must be between 1 and 500.", "error");
  const type = $("giftType").value;
  const gift = {
    type,
    item: type === "food" ? $("giftFood").value : "coins",
    amount,
    message: $("giftMessage").value.trim()
  };
  const uids = target === "*" ? Object.keys(users) : [target];
  if (target === "*" && !confirm(`Send this gift to all ${uids.length} players?`)) return;

  $("giftButton").disabled = true;
  setStatus($("giftStatus"), "Sending...");
  try {
    // One update writes every player's copy at once
    await sendToInbox(uids, gift);
    setStatus($("giftStatus"), uids.length > 1 ? `Sent to ${uids.length} players!` : "Sent! It pops up next time their game is open.", "ok");
    $("giftMessage").value = "";
  } catch (err) {
    setStatus($("giftStatus"), friendlyError(err), "error");
  }
  $("giftButton").disabled = false;
});

// What an inbox entry did, for the history table
function describeEntry(g) {
  switch (g.type) {
    case "coins": return { icon: "img/icons/Icon_Coin.png", title: `${g.amount} coins`, kind: "Gift" };
    case "food": return { icon: `img/icons/Icon_Food_${esc(g.item)}.png`, title: `${g.amount} ${esc(g.item)}`, kind: "Gift" };
    case "add_clothing": return { swatch: hexOf(g.colorHex), title: esc(g.name || g.template), kind: "New clothing" };
    case "remove_clothing": return { title: `Removed ${esc(g.name || "item")}`, kind: "Edit" };
    case "edit": {
      const parts = [];
      if (g.coins != null) parts.push(`Coins ${g.coins}`);
      if (g.stylePoints != null) parts.push(`Style pts ${g.stylePoints}`);
      Object.entries(g.stats || {}).forEach(([k, v]) => parts.push(`${k[0].toUpperCase() + k.slice(1)} ${v}`));
      Object.entries(g.food || {}).forEach(([k, v]) => parts.push(`${k} ×${v}`));
      if (g.resetWeek) parts.push("New week");
      if (g.day != null) parts.push(`Day ${g.day}`);
      return { title: esc(parts.join(", ") || "No changes"), kind: "Edit" };
    }
    default: return { title: esc(g.type || "Unknown"), kind: "Other" };
  }
}

function renderGiftLog() {
  const all = [];
  Object.entries(users).forEach(([uid, u]) => Object.values(u.inbox || {}).forEach((g) => all.push({ uid, u, g })));
  all.sort((a, b) => (b.g.sentAtUtcMs || 0) - (a.g.sentAtUtcMs || 0));
  $("giftLog").innerHTML = all.length ? all.slice(0, 40).map(({ u, g }) => {
    const d = describeEntry(g);
    const thumb = d.icon ? `<span class="thumb icon"><img class="pixel" src="${d.icon}" alt=""></span>`
      : d.swatch ? `<span class="thumb icon"><span class="swatch" style="background:#${d.swatch}"></span></span>`
      : `<span class="thumb icon"><svg><use href="#i-players"/></svg></span>`;
    return `
    <tr>
      <td><div class="cell-main">${thumb}
        <div><div class="cell-title">${d.title}</div><div class="sub">${d.kind}${g.message ? ` · "${esc(g.message)}"` : ""}</div></div></div></td>
      <td>${esc(playerName(u))}</td>
      <td class="muted">${timeAgo(g.sentAtUtcMs)}</td>
      <td>${g.claimed ? badge("Applied", "good") : badge("Waiting")}</td>
    </tr>`;
  }).join("") : emptyRow(4, "Nothing sent yet.");
}

// ---------- Inbox (gifts and admin edits) ----------
// Admins never write a player's save directly: the game would overwrite it
// while it's open. Entries go to users/{uid}/inbox and the game applies them.
async function sendToInbox(uids, entry) {
  const full = { ...entry, from: "Wardrobe team", sentAtUtcMs: Date.now(), claimed: false };
  if (!full.message) delete full.message;
  const updates = {};
  uids.forEach((uid) => { updates[`users/${uid}/inbox/${push(ref(db, `users/${uid}/inbox`)).key}`] = full; });
  await update(ref(db), updates);
}

document.querySelectorAll("#editDialog [data-close], #clothingDialog [data-close]").forEach((b) =>
  b.addEventListener("click", () => b.closest("dialog").close()));

// ----- Edit player -----
const editForm = $("editForm");
$("editFood").innerHTML = FOODS.map((f) => `<label class="field"><span class="field-label">${f}</span><input data-food="${f}" type="number" min="0" max="999"></label>`).join("");
let editingPlayer = null;
let editStart = {};

function currentEditValues() {
  const v = {
    coins: editForm.coins.value, stylePoints: editForm.stylePoints.value, day: editForm.day.value,
    resetWeek: editForm.resetWeek.checked
  };
  STATS.forEach((k) => (v[k] = editForm[k].value));
  editForm.querySelectorAll("[data-food]").forEach((el) => (v["food:" + el.dataset.food] = el.value));
  return v;
}

function openEditPlayer(uid) {
  const u = users[uid];
  if (!u) return;
  editingPlayer = uid;
  const b = u.buddy || {};
  const w = currentWeek(u);
  $("editTitle").textContent = `Edit ${playerName(u)}`;
  editForm.coins.value = b.coins ?? 0;
  editForm.stylePoints.value = b.stylePoints ?? 0;
  editForm.hunger.value = Math.round(hungerNow(u) ?? 100);
  ["happiness", "comfort", "confidence", "freshness"].forEach((k) => (editForm[k].value = Math.round(b[k] ?? 100)));
  editForm.querySelectorAll("[data-food]").forEach((el) => {
    el.value = (u.inventory?.food || []).find((f) => f.id === el.dataset.food)?.count ?? 0;
  });
  editForm.day.value = w && !w.completed ? Math.min(5, Math.max(1, w.day || 1)) : 1;
  editForm.resetWeek.checked = false;
  editForm.message.value = "";
  updateLevelHint();
  setStatus($("editStatus"), "");
  editStart = currentEditValues();
  $("editDialog").showModal();
}

function updateLevelHint() {
  $("editLevelHint").textContent = `Level ${levelFor(parseInt(editForm.stylePoints.value, 10) || 0)}`;
}
editForm.stylePoints.addEventListener("input", updateLevelHint);

editForm.addEventListener("submit", async (e) => {
  e.preventDefault();
  const now = currentEditValues();
  const changed = (k) => now[k] !== editStart[k];
  const int = (k, lo, hi) => Math.max(lo, Math.min(hi, parseInt(now[k], 10) || 0));
  const entry = { type: "edit" };
  if (changed("coins")) entry.coins = int("coins", 0, 99999);
  if (changed("stylePoints")) entry.stylePoints = int("stylePoints", 0, 99999);
  STATS.forEach((k) => { if (changed(k)) (entry.stats ??= {})[k] = int(k, 0, 100); });
  FOODS.forEach((f) => { if (changed("food:" + f)) (entry.food ??= {})[f] = int("food:" + f, 0, 999); });
  if (now.resetWeek) entry.resetWeek = true;
  if (changed("day") || now.resetWeek) entry.day = int("day", 1, 5);
  entry.message = editForm.message.value.trim();

  if (Object.keys(entry).length <= 2) return setStatus($("editStatus"), "Change at least one value first.", "error");
  $("editSave").disabled = true;
  setStatus($("editStatus"), "Sending...");
  try {
    await sendToInbox([editingPlayer], entry);
    $("editDialog").close();
    toast(`Sent to ${playerName(users[editingPlayer])}. It's applied when their game is open.`);
  } catch (err) {
    setStatus($("editStatus"), friendlyError(err), "error");
  }
  $("editSave").disabled = false;
});

// ----- Give clothing -----
const clothingForm = $("clothingForm");
let clothingPlayer = null;
clothingForm.template.innerHTML = GARMENTS.map(([id, name, slot]) => `<option value="${id}">${name} (${slot})</option>`).join("");
clothingForm.template.addEventListener("change", () => {
  clothingForm.tags.value = GARMENTS.find((g) => g[0] === clothingForm.template.value)[3];
});

function openGiveClothing(uid) {
  if (!users[uid]) return;
  clothingPlayer = uid;
  $("clothingTitle").textContent = `Give clothing to ${playerName(users[uid])}`;
  clothingForm.reset();
  clothingForm.colorHex.value = "#e5484d";
  clothingForm.tags.value = GARMENTS[0][3];
  $("tagList").innerHTML = knownTags().map((t) => `<option value="${esc(t)}">`).join("");
  setStatus($("clothingStatus"), "");
  $("clothingDialog").showModal();
}

clothingForm.addEventListener("submit", async (e) => {
  e.preventDefault();
  const garment = GARMENTS.find((g) => g[0] === clothingForm.template.value);
  const entry = {
    type: "add_clothing",
    template: garment[0],
    colorHex: clothingForm.colorHex.value.toUpperCase(),
    name: clothingForm.name.value.trim() || garment[1],
    tags: clothingForm.tags.value.split(",").map((t) => t.trim()).filter(Boolean).join(","),
    message: clothingForm.message.value.trim()
  };
  $("clothingSave").disabled = true;
  setStatus($("clothingStatus"), "Sending...");
  try {
    await sendToInbox([clothingPlayer], entry);
    $("clothingDialog").close();
    toast(`Sent "${entry.name}". It appears in their wardrobe when their game is open.`);
  } catch (err) {
    setStatus($("clothingStatus"), friendlyError(err), "error");
  }
  $("clothingSave").disabled = false;
});

// ---------- Stats ----------
function renderStats() {
  const list = Object.values(users);
  const dayMs = 86400000;
  const activeToday = list.filter((u) => Date.now() - lastActive(u) < dayMs).length;
  const avgLevel = list.length ? (list.reduce((s, u) => s + (u.buddy?.level || 1), 0) / list.length).toFixed(1) : "0";
  const items = list.reduce((s, u) => s + Object.keys(u.wardrobe || {}).length, 0);
  const coins = list.reduce((s, u) => s + (u.buddy?.coins || 0), 0);
  const gifts = list.reduce((s, u) => s + Object.values(u.inbox || {}).filter((g) => g.type === "coins" || g.type === "food").length, 0);
  const tiles = [
    ["Players", list.length],
    ["Active today", activeToday],
    ["Average level", avgLevel],
    ["Clothes saved", items],
    ["Coins held", coins],
    ["Gifts sent", gifts]
  ];
  $("statTiles").innerHTML = tiles.map(([l, n]) => `<div class="stat"><span class="label">${l}</span><span class="value">${n}</span></div>`).join("");

  const snacks = {};
  list.forEach((u) => Object.values(u.purchases || {}).forEach((p) => (snacks[p.itemId] = (snacks[p.itemId] || 0) + 1)));
  renderBars("snackChart", snacks, (k) => k, "No snacks bought yet.");

  const events = {};
  list.forEach((u) => Object.values(u.progress || {}).forEach((w) => (w.dayEvents || []).forEach((id) => id && (events[id] = (events[id] || 0) + 1))));
  renderBars("eventChart", events, (k) => occasions[k]?.title || k, "No days finished yet.");
}

function renderBars(id, counts, label, emptyText) {
  const entries = Object.entries(counts).sort((a, b) => b[1] - a[1]).slice(0, 8);
  const max = Math.max(1, ...entries.map((e) => e[1]));
  $(id).innerHTML = entries.length
    ? `<div class="meter-list">${entries.map(([k, v]) => meterRow(label(k), v, max)).join("")}</div>`
    : emptyBlock(emptyText);
}

function renderBoard(id, snap, value) {
  const rows = [];
  snap.forEach((child) => { rows.push(child.val()); });
  rows.reverse();
  $(id).innerHTML = `<table class="table"><tbody>${rows.length
    ? rows.map((u, i) => `<tr><td class="rank">${i + 1}</td><td>${esc(playerName(u))}</td><td class="num muted">${value(u)}</td></tr>`).join("")
    : emptyRow(3, "No players yet.")}</tbody></table>`;
}

// Keep "x min ago" and hunger fresh
setInterval(() => { if (!$("appView").hidden) renderPlayers(); }, 60000);

updateGiftPreview();
show("boot");
