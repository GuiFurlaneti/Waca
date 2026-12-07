import { useEffect, useState } from "react";
import { Icone } from "./Icone";
import { Modal } from "./Modal";

/** Evento do Chrome/Edge que permite abrir o convite nativo de instalação. */
interface EventoDeInstalacao extends Event {
  prompt: () => Promise<void>;
  userChoice: Promise<{ outcome: "accepted" | "dismissed" }>;
}

const CHAVE = "waca:instalacao-dispensada-em";
const ESPERA = 14 * 24 * 60 * 60 * 1000;

// Pode disparar antes de o React montar; guardado aqui para não se perder.
let convite: EventoDeInstalacao | null = null;
const ouvintes = new Set<() => void>();
window.addEventListener("beforeinstallprompt", (e) => {
  e.preventDefault();
  convite = e as EventoDeInstalacao;
  ouvintes.forEach((f) => f());
});

export const instalado = () => window.matchMedia("(display-mode: standalone)").matches || (navigator as { standalone?: boolean }).standalone === true;
const celular = () => /android|iphone|ipad|ipod/i.test(navigator.userAgent) || (navigator.maxTouchPoints > 1 && /macintosh/i.test(navigator.userAgent));
const ios = () => celular() && !/android/i.test(navigator.userAgent);
const dispensado = () => Date.now() - Number(localStorage.getItem(CHAVE) ?? 0) < ESPERA;

/** Sugestão discreta de instalação, só no navegador de um celular ou tablet. Dispensada, volta em 14 dias. */
export function InstalarApp() {
  const [visivel, setVisivel] = useState(() => celular() && !instalado() && !dispensado());
  const [nativo, setNativo] = useState(convite !== null);
  const [instrucoes, setInstrucoes] = useState(false);

  useEffect(() => {
    const aoReceber = () => setNativo(true);
    const aoInstalar = () => setVisivel(false);
    ouvintes.add(aoReceber);
    window.addEventListener("appinstalled", aoInstalar);
    return () => {
      ouvintes.delete(aoReceber);
      window.removeEventListener("appinstalled", aoInstalar);
    };
  }, []);

  if (!visivel) return null;

  function dispensar() {
    localStorage.setItem(CHAVE, String(Date.now()));
    setVisivel(false);
  }

  async function instalar() {
    if (!convite) {
      setInstrucoes(true);
      return;
    }
    const evento = convite;
    convite = null;
    setNativo(false);
    await evento.prompt();
    if ((await evento.userChoice).outcome === "accepted") setVisivel(false);
    else dispensar();
  }

  return (
    <>
    <aside className="instalar" aria-label="Instalar o aplicativo">
      <img src="/icones/icone-192.png" alt="" />
      <div>
        <strong>Waca</strong>
        <span>Instale nosso aplicativo para acessar mais rapidamente.</span>
        <button type="button" className="instalar-botao" onClick={() => void instalar()}>
          <Icone nome="download" /> Instalar aplicativo
        </button>
      </div>
      <button type="button" className="instalar-fechar" onClick={dispensar} aria-label="Dispensar a sugestão">
        <Icone nome="x-lg" />
      </button>
    </aside>
      {instrucoes && !nativo && (
        <Modal titulo="Adicionar à tela inicial" aoFechar={() => setInstrucoes(false)}>
          {ios() ? (
            <ol>
              <li>
                Toque em <Icone nome="box-arrow-up" /> Compartilhar, na barra do navegador.
              </li>
              <li>Escolha “Adicionar à Tela de Início”.</li>
              <li>Toque em “Adicionar”.</li>
            </ol>
          ) : (
            <ol>
              <li>
                Abra o menu <Icone nome="three-dots-vertical" /> do navegador.
              </li>
              <li>Escolha “Instalar app” ou “Adicionar à tela inicial”.</li>
              <li>Confirme.</li>
            </ol>
          )}
        </Modal>
      )}
    </>
  );
}
