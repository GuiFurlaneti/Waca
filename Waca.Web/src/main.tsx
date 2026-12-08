import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { App } from "./App";
import { InstalarApp } from "./componentes/InstalarApp";
import "bootstrap-icons/font/bootstrap-icons.css";
import "./estilos.css";
import "./inicio.css";

createRoot(document.getElementById("raiz")!).render(
  <StrictMode>
    <App />
    <InstalarApp />
  </StrictMode>,
);

// Necessário para o navegador oferecer a instalação. Só guarda arquivos estáticos.
if ("serviceWorker" in navigator) window.addEventListener("load", () => void navigator.serviceWorker.register("/sw.js"));
