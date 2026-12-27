"use strict";
(() => {
  const $ = (id) => document.getElementById(id);
  const KEY = "snip.links";
  const show = (el, v) => el.classList.toggle("hidden", !v);
  const esc = (v) => { const s = document.createElement("span"); s.textContent = v ?? ""; return s.innerHTML; };
  const saved = () => JSON.parse(localStorage.getItem(KEY) || "[]");
  const save = (links) => localStorage.setItem(KEY, JSON.stringify(links.slice(0, 20)));

  async function api(path, options = {}) {
    const res = await fetch(path, { ...options, headers: { "Content-Type": "application/json" } });
    const body = await res.json().catch(() => null);
    if (!res.ok) {
      if (res.status === 429) throw new Error("Too many new links in a short time. Please wait a minute and try again.");
      throw new Error(body?.errors ? Object.values(body.errors).flat().join(" ") : (body?.detail || body?.title || `Request failed (${res.status}).`));
    }
    return body;
  }

  $("shorten-form").onsubmit = async (e) => {
    e.preventDefault();
    show($("error"), false);
    $("submit").disabled = true;
    try {
      const expires = $("expires").value;
      const link = await api("/links", { method: "POST", body: JSON.stringify({
        url: $("url").value.trim(), expiresAt: expires ? new Date(`${expires}T23:59:59`).toISOString() : null }) });
      $("short-url").textContent = link.shortUrl;
      $("short-url").href = link.shortUrl;
      $("result").classList.remove("hidden");
      save([{ code: link.code, shortUrl: link.shortUrl, url: link.url, clicks: 0, expired: false }, ...saved().filter((l) => l.code !== link.code)]);
      $("url").value = ""; $("expires").value = "";
      render();
    } catch (err) {
      $("error").textContent = err.message; show($("error"), true);
    } finally {
      $("submit").disabled = false;
    }
  };

  $("copy").onclick = async () => {
    await navigator.clipboard.writeText($("short-url").textContent);
    $("copy").textContent = "Copied";
    setTimeout(() => ($("copy").textContent = "Copy"), 1500);
  };

  function render() {
    const links = saved();
    $("links").innerHTML = links.length ? links.map((l) => `
      <tr>
        <td><a class="mono" href="${esc(l.shortUrl)}" target="_blank" rel="noopener">${esc(l.code)}</a>
          ${l.expired ? '<span class="pill red">Expired</span>' : ""}</td>
        <td class="muted" style="max-width: 320px; overflow: hidden; text-overflow: ellipsis; white-space: nowrap;" title="${esc(l.url)}">${esc(l.url)}</td>
        <td class="num">${l.clicks}</td>
        <td class="num"><button class="secondary small" data-code="${esc(l.code)}" type="button">Remove</button></td>
      </tr>`).join("") : `<tr><td colspan="4" class="empty">Links you shorten here show up in this list.</td></tr>`;
    $("links").querySelectorAll("button[data-code]").forEach((b) =>
      (b.onclick = () => { save(saved().filter((l) => l.code !== b.dataset.code)); render(); }));
  }

  async function refresh() {
    const links = saved();
    await Promise.all(links.map(async (l) => {
      try {
        const stats = await api(`/links/${encodeURIComponent(l.code)}`);
        l.clicks = stats.clicks; l.expired = stats.expired;
      } catch { /* the link may have been cleared from the demo database */ }
    }));
    save(links);
    render();
  }
  $("refresh").onclick = refresh;

  render();
  refresh();
})();
