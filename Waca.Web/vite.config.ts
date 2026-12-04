import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import pacote from "./package.json" with { type: "json" };

// Em desenvolvimento o front e a API ficam na MESMA ORIGEM (http://localhost:5173) por meio de proxy:
// os cookies da API são SameSite=Strict e não há CORS configurado.
// Só no build: o servidor de desenvolvimento do Vite precisa de scripts embutidos. Em produção, o servidor que entrega
// os arquivos deve repetir esta política como cabeçalho, acrescentando frame-ancestors 'none'.
const POLITICA =
  "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; font-src 'self' data:; " +
  "connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'";

export default defineConfig({
  // A versão exibida no app vem só do package.json.
  define: { __VERSAO__: JSON.stringify(pacote.version) },
  plugins: [
    react(),
    {
      name: "politica-de-conteudo",
      apply: "build",
      transformIndexHtml: () => [
        { tag: "meta", attrs: { "http-equiv": "Content-Security-Policy", content: POLITICA }, injectTo: "head-prepend" },
        { tag: "meta", attrs: { name: "referrer", content: "no-referrer" }, injectTo: "head-prepend" },
      ],
    },
  ],
  server: {
    port: 5173,
    strictPort: true,
    proxy: {
      // WACA_API permite apontar para a API no contêiner (http://localhost:5288).
      "/api": { target: process.env.WACA_API ?? "https://localhost:7036", secure: false, changeOrigin: false },
    },
  },
});
