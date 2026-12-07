// Cache só de recursos estáticos. A API nunca passa por aqui: dados e imagens de pessoas não ficam no aparelho.
const CACHE = "waca-estaticos-v1";
const FIXOS = ["/offline.html", "/waca-simbolo-preta.svg", "/icones/icone-192.png"];

self.addEventListener("install", (evento) => {
  evento.waitUntil(caches.open(CACHE).then((c) => c.addAll(FIXOS)).then(() => self.skipWaiting()));
});

self.addEventListener("activate", (evento) => {
  evento.waitUntil(
    caches
      .keys()
      .then((nomes) => Promise.all(nomes.filter((n) => n !== CACHE).map((n) => caches.delete(n))))
      .then(() => self.clients.claim()),
  );
});

self.addEventListener("fetch", (evento) => {
  const pedido = evento.request;
  const url = new URL(pedido.url);
  if (pedido.method !== "GET" || url.origin !== self.location.origin || url.pathname.startsWith("/api/")) return;

  // A página vem sempre da rede; sem conexão, um aviso simples.
  if (pedido.mode === "navigate") {
    evento.respondWith(fetch(pedido).catch(() => caches.match("/offline.html")));
    return;
  }

  // Arquivos do build têm o hash no nome, então podem ficar em cache; ícones e logos também.
  if (!url.pathname.startsWith("/assets/") && !url.pathname.startsWith("/icones/") && !url.pathname.startsWith("/fontes/") && !url.pathname.endsWith(".svg") && url.pathname !== "/rats-logo.png" && url.pathname !== "/acertos-logo.png") return;

  evento.respondWith(
    caches.match(pedido).then(
      (guardado) =>
        guardado ||
        fetch(pedido).then((resposta) => {
          if (resposta.ok) {
            const copia = resposta.clone();
            void caches.open(CACHE).then((c) => c.put(pedido, copia));
          }
          return resposta;
        }),
    ),
  );
});
