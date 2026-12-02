/*
 * Service worker de GTE (PWA). Hace lo MINIMO a proposito:
 *  - <base>/assets/* (JS/CSS con hash en el nombre): cache primero. Nunca cambian de contenido.
 *  - Navegaciones (index.html y rutas de la SPA): red primero; si no hay red, el index.html
 *    guardado, para que el shell abra. Los datos NO se guardan: sin red la app abre pero las
 *    pantallas muestran el error normal de conexion.
 *  - <base>/api, /hubs, /health y todo lo que no sea GET del mismo origen: NO se intercepta. Los
 *    datos, la sesion y SignalR siempre van a la red; guardar respuestas de la API podria
 *    mostrar informacion vieja o de otra sesion.
 * Este archivo se sirve con no-cache (Program.cs, ConfigurarCacheSpa): si se cacheara un anio,
 * un cambio aqui nunca llegaria a los usuarios.
 */
// La app vive bajo una ruta base (hoy /GTE/): se deduce de donde se sirve este archivo.
const BASE = new URL("./", self.location).pathname;
const CACHE = "gte-shell-v2";
const SHELL = BASE + "index.html";

self.addEventListener("install", (evento) => {
  evento.waitUntil(
    caches.open(CACHE).then((c) => c.add(new Request(SHELL, { cache: "reload" }))).catch(() => {}),
  );
  self.skipWaiting();
});

self.addEventListener("activate", (evento) => {
  evento.waitUntil(
    caches.keys()
      .then((claves) => Promise.all(claves.filter((k) => k !== CACHE).map((k) => caches.delete(k))))
      .then(() => self.clients.claim()),
  );
});

self.addEventListener("fetch", (evento) => {
  const peticion = evento.request;
  if (peticion.method !== "GET") return;
  const url = new URL(peticion.url);
  if (url.origin !== self.location.origin) return;
  if (url.pathname.startsWith(BASE + "api/") || url.pathname.startsWith(BASE + "hubs/") || url.pathname === BASE + "health") return;

  if (url.pathname.startsWith(BASE + "assets/")) {
    evento.respondWith(
      caches.open(CACHE).then(async (cache) => {
        const guardado = await cache.match(peticion);
        if (guardado) return guardado;
        const respuesta = await fetch(peticion);
        if (respuesta.ok) cache.put(peticion, respuesta.clone());
        return respuesta;
      }),
    );
    return;
  }

  if (peticion.mode === "navigate") {
    evento.respondWith(
      fetch(peticion)
        .then((respuesta) => {
          if (respuesta.ok) {
            // El clon se saca AQUI, antes de devolver la respuesta: dentro del .then de
            // caches.open el cuerpo ya estaria consumido ("Response body is already used").
            const copia = respuesta.clone();
            caches.open(CACHE).then((c) => c.put(SHELL, copia)).catch(() => {});
          }
          return respuesta;
        })
        .catch(async () => (await caches.match(SHELL)) ?? Response.error()),
    );
  }
});
