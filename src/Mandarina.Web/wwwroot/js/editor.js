// El sitio entero vive en `content`. Escribir cambia un texto de ese objeto; lo que cambia la
// estructura (mover, agregar, esconder) le pide al servidor que pinte de nuevo la página.
const $ = (id) => document.getElementById(id);
const { slug, antiforgery } = document.body.dataset;
const api = `/api/sitios/${encodeURIComponent(slug)}`;
const stage = $("stage");

let content = JSON.parse($("content").textContent);
let version = Number(document.body.dataset.version);

const KINDS = {
  cover: { name: "Portada", make: () => ({ title: "", text: "", button: "", photo: null }) },
  text: { name: "Texto", make: () => ({ title: "", body: "", photo: null }) },
  list: { name: "Lista con precios", make: () => ({ title: "", note: "", items: [newItem()] }) },
  gallery: { name: "Fotos", make: () => ({ title: "", photos: [] }) },
  hours: { name: "Horario", make: () => ({ title: "Horario", days: Array.from({ length: 7 }, () => ({ opens: "08:00", closes: "18:00" })) }) },
  contact: { name: "Contacto", make: () => ({ title: "Contacto", text: "", whatsApp: "", address: "", email: "", instagram: "" }) },
};
const newItem = () => ({ name: "", detail: "", price: "" });

// ---- Rutas dentro del documento: "/sections/2/items/0/name" ----

function locate(path) {
  const keys = path.slice(1).split("/");
  const last = keys.pop();
  const parent = keys.reduce((node, key) => node[key], content);
  return { parent, key: Array.isArray(parent) ? Number(last) : last };
}

function set(path, value) {
  const { parent, key } = locate(path);
  parent[key] = value;
}

function remove(path) {
  const { parent, key } = locate(path);
  if (Array.isArray(parent)) parent.splice(key, 1);
  else parent[key] = null;
}

function moveUp(path) {
  const { parent, key } = locate(path);
  if (key > 0) [parent[key - 1], parent[key]] = [parent[key], parent[key - 1]];
}

// ---- Servidor ----

async function send(url, options = {}) {
  let response;
  try {
    response = await fetch(url, { ...options, headers: { "X-Antiforgery": antiforgery, ...options.headers } });
  } catch {
    throw Object.assign(new Error("Sin conexión. Se guardará al volver."), { retry: true });
  }
  if (response.redirected && new URL(response.url).pathname === "/entrar") throw new Error("Tu sesión terminó. Entra de nuevo en otra pestaña.");
  if (response.ok) return response;
  const body = await response.json().catch(() => ({}));
  throw Object.assign(new Error(body.mensaje ?? "Algo falló. Inténtalo de nuevo."), { status: response.status });
}
const json = (body) => ({ headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) });

function say(text, bad = false) {
  $("state").textContent = text;
  $("state").classList.toggle("bad", bad);
}

// ---- Guardar ----

let timer;
let dirty = false;
let saving = null;
let blocked = false; // Otra pestaña guardó: seguir escribiendo encima borraría lo suyo.

function changed() {
  dirty = true;
  if (blocked) return;
  say("Guardando…");
  clearTimeout(timer);
  timer = setTimeout(save, 700);
}

/** Guarda lo pendiente. Si ya hay un guardado en camino, espera y guarda lo que falte. */
async function save() {
  clearTimeout(timer);
  if (saving) await saving;
  if (!dirty || blocked) return !dirty;
  dirty = false;
  saving = (async () => {
    try {
      const response = await send(`${api}/borrador?version=${version}`, { method: "PUT", ...json(content) });
      version = (await response.json()).version;
      if (!dirty) say("Guardado");
      return true;
    } catch (error) {
      dirty = true;
      blocked = error.status === 409;
      say(error.message, true);
      if (error.retry) timer = setTimeout(save, 5000);
      return false;
    }
  })();
  const ok = await saving;
  saving = null;
  return ok;
}

addEventListener("beforeunload", (event) => { if (dirty) event.preventDefault(); });

// ---- Deshacer ----

const past = [];
const snapshot = () => JSON.stringify(content);

function remember(before = snapshot()) {
  if (past.at(-1) !== before) past.push(before);
  if (past.length > 60) past.shift();
  $("undo").disabled = false;
}

$("undo").addEventListener("click", () => {
  const before = past.pop();
  $("undo").disabled = past.length === 0;
  if (!before) return;
  content = JSON.parse(before);
  changed();
  render();
});

// ---- Pintar ----

let painting = 0;
async function render() {
  const turn = ++painting;
  drawPanel();
  try {
    const html = await (await send("?handler=Vista", { method: "POST", ...json(content) })).text();
    if (turn !== painting) return; // Ya se pidió otra más nueva.
    const top = stage.scrollTop;
    stage.innerHTML = html; // Viene de nuestra plantilla, que escapa todo lo que escribió el dueño.
    applyColors();
    stage.scrollTo({ top, behavior: "instant" });
  } catch (error) {
    say(error.message, true);
  }
}

function applyColors() {
  const site = stage.querySelector(".site");
  for (const [name, value] of Object.entries(JSON.parse(site.dataset.colors))) site.style.setProperty(name, value);
}

function button(label, onClick, disabled = false) {
  const element = Object.assign(document.createElement("button"), { type: "button", textContent: label, disabled });
  element.addEventListener("click", onClick);
  return element;
}

function drawPanel() {
  $("sections").replaceChildren(...content.sections.map((section, index) => {
    const li = document.createElement("li");
    li.classList.toggle("off", section.hidden);
    const go = button(section.title || KINDS[section.kind].name, () => {
      closePanel();
      stage.querySelector(`#seccion-${index + 1}`)?.scrollIntoView();
    });
    go.className = "go";
    const tools = document.createElement("div");
    const path = `/sections/${index}`;
    tools.append(
      button("Subir", () => change(() => moveUp(path)), index === 0),
      button(section.hidden ? "Mostrar" : "Esconder", () => change(() => { section.hidden = !section.hidden; })),
      button("Quitar", () => change(() => remove(path))),
    );
    li.append(go, tools);
    return li;
  }));
  $("accent").value = content.style.accent;
  for (const name of ["paper", "type"]) {
    for (const input of $(name).querySelectorAll("input")) input.checked = input.value === content.style[name];
  }
}

/** Un cambio de estructura: se puede deshacer, se guarda y se vuelve a pintar. */
function change(edit) {
  remember();
  edit();
  changed();
  return render();
}

// ---- Escribir sobre la página ----

let beforeTyping = null;
const edited = (event) => event.target.closest?.("[data-edit]");

stage.addEventListener("focusin", (event) => { if (edited(event)) beforeTyping = snapshot(); });

stage.addEventListener("input", (event) => {
  const field = edited(event);
  if (!field) return;
  if (beforeTyping) { remember(beforeTyping); beforeTyping = null; }
  // El navegador deja un salto suelto al borrar todo: así el campo vacío muestra su pista.
  if (field.textContent.trim() === "") field.textContent = "";
  const text = "lines" in field.dataset ? field.textContent : field.textContent.replace(/\s+/g, " ");
  set(field.dataset.edit, text.trim());
  changed();
});

stage.addEventListener("focusout", (event) => {
  // El título de una sección también sale en el panel y en el menú del sitio.
  if (edited(event)?.dataset.edit.endsWith("/title")) drawPanel();
});

stage.addEventListener("keydown", (event) => {
  const field = edited(event);
  if (field && event.key === "Enter" && !("lines" in field.dataset)) {
    event.preventDefault();
    field.blur();
  }
});

stage.addEventListener("change", ({ target }) => {
  if (target.dataset.time) {
    if (target.value) { remember(); set(target.dataset.time, target.value); changed(); }
  } else if (target.dataset.open) {
    change(() => set(target.dataset.open, target.checked ? { opens: "08:00", closes: "18:00" } : { opens: "", closes: "" }));
  }
});

stage.addEventListener("click", async (event) => {
  if (event.target.closest("a")) event.preventDefault(); // Aquí los enlaces no llevan a ninguna parte.
  const tool = event.target.closest("[data-do]");
  if (!tool) return;
  const { path } = tool.dataset;
  if (tool.dataset.do === "up") change(() => moveUp(path));
  if (tool.dataset.do === "remove") change(() => remove(path));
  if (tool.dataset.do === "photo") pickPhotos(([photo]) => change(() => set(path, photo)));
  if (tool.dataset.do === "add-photo") {
    pickPhotos((photos) => change(() => { const { parent, key } = locate(path); parent[key].push(...photos); }), true);
  }
  if (tool.dataset.do === "add-item") {
    const { parent, key } = locate(path);
    await change(() => parent[key].push(newItem()));
    stage.querySelector(`[data-edit="${path}/${locate(path).parent[locate(path).key].length - 1}/name"]`)?.focus();
  }
});

// ---- Fotos ----

let onPhotos;
function pickPhotos(callback, many = false) {
  onPhotos = callback;
  $("file").multiple = many;
  $("file").value = "";
  $("file").click();
}

$("file").addEventListener("change", async () => {
  const photos = [];
  try {
    for (const file of $("file").files) {
      say(photos.length ? `Subiendo la foto ${photos.length + 1}…` : "Subiendo la foto…");
      const response = await send(`${api}/fotos`, { method: "POST", body: await shrink(file) });
      photos.push(await response.json());
    }
  } catch (error) {
    say(error.message, true);
  }
  if (photos.length) onPhotos(photos);
});

/** Máximo 1600 px. Al redibujarla se pierden también los datos ocultos, como el lugar donde se tomó. */
async function shrink(file) {
  const image = await createImageBitmap(file).catch(() => { throw new Error("Esa foto no se pudo leer."); });
  const scale = Math.min(1, 1600 / Math.max(image.width, image.height));
  const canvas = Object.assign(document.createElement("canvas"), { width: Math.round(image.width * scale), height: Math.round(image.height * scale) });
  canvas.getContext("2d").drawImage(image, 0, 0, canvas.width, canvas.height);
  const to = (type) => new Promise((done) => canvas.toBlob(done, type, 0.82));
  const webp = await to("image/webp");
  return webp.type === "image/webp" ? webp : to("image/jpeg"); // Safari no escribe WebP.
}

// ---- Panel ----

$("add").addEventListener("change", async () => {
  const kind = $("add").value;
  $("add").value = "";
  if (!kind) return;
  await change(() => content.sections.push({ kind, hidden: false, ...KINDS[kind].make() }));
  closePanel();
  stage.querySelector(".block:last-of-type")?.scrollIntoView();
});

let beforeColor = null;
$("accent").addEventListener("input", () => {
  beforeColor ??= snapshot();
  content.style.accent = $("accent").value;
  render();
});
$("accent").addEventListener("change", () => { if (beforeColor) remember(beforeColor); beforeColor = null; changed(); });

for (const name of ["paper", "type"]) {
  $(name).addEventListener("change", ({ target }) => change(() => { content.style[name] = target.value; }));
}

$("phone").addEventListener("click", () => {
  const on = stage.classList.toggle("phone");
  $("phone").setAttribute("aria-pressed", String(on));
});

function closePanel() {
  $("panel").classList.remove("open");
  $("toggle").setAttribute("aria-expanded", "false");
}
$("toggle").addEventListener("click", () => {
  $("toggle").setAttribute("aria-expanded", String($("panel").classList.toggle("open")));
});

// ---- Publicar ----

$("publish").addEventListener("click", async () => {
  $("publish").disabled = true;
  try {
    if (!await save()) return;
    await send(`${api}/publicar`, { method: "POST", ...json({ version }) });
    say("Publicado");
    $("view").hidden = false;
    await drawReleases();
  } catch (error) {
    say(error.message, true);
  } finally {
    $("publish").disabled = false;
  }
});

const when = new Intl.DateTimeFormat("es", { day: "numeric", month: "short", hour: "numeric", minute: "2-digit" });

async function drawReleases() {
  const { actual, versiones } = await (await send(`${api}/versiones`)).json();
  if (versiones.length === 0) { $("releases").textContent = "Todavía no publicas. Nadie ve los cambios hasta que lo hagas."; return; }
  $("releases").replaceChildren(...versiones.map(({ number, publishedAt }) => {
    const li = document.createElement("li");
    li.append(when.format(new Date(publishedAt)));
    li.append(number === actual ? " (la actual)" : button("Volver a esta", async () => {
      try {
        if (!await save()) return;
        await send(`${api}/versiones/${number}/restaurar`, { method: "POST" });
        location.reload();
      } catch (error) {
        say(error.message, true);
      }
    }));
    return li;
  }));
}

applyColors();
drawPanel();
drawReleases().catch((error) => say(error.message, true));
