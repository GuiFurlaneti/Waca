import { createContext, useContext, useEffect, useRef, useState } from "react";
import { Icone } from "./Icone";
import { useDevolverFoco } from "./Foco";

const TituloDoModal = createContext<(titulo: string | null) => void>(() => {});

/** Enquanto o componente estiver na tela, o diálogo em volta mostra este título (por exemplo, "Revisar acerto"). */
export function useTituloDoModal(titulo: string | undefined) {
  const definir = useContext(TituloDoModal);
  useEffect(() => {
    if (!titulo) return;
    definir(titulo);
    return () => definir(null);
  }, [titulo, definir]);
}

/** Diálogo nativo: foco preso, Esc fecha. */
export function Modal({ titulo, aoFechar, children }: { titulo: string; aoFechar: () => void; children: React.ReactNode }) {
  const dialogo = useRef<HTMLDialogElement>(null);
  const [outro, setOutro] = useState<string | null>(null);
  useDevolverFoco();
  useEffect(() => {
    if (!dialogo.current?.open) dialogo.current?.showModal();
  }, []);
  return (
    <dialog ref={dialogo} className="modal" onClose={(e) => e.target === dialogo.current && aoFechar()} aria-label={outro ?? titulo}>
      <div className="modal-topo">
        <h2>{outro ?? titulo}</h2>
        <button type="button" className="fechar" onClick={aoFechar} aria-label="Fechar">
          <Icone nome="x-lg" />
        </button>
      </div>
      <TituloDoModal.Provider value={setOutro}>{children}</TituloDoModal.Provider>
    </dialog>
  );
}
