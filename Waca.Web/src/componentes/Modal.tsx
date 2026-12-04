import { useEffect, useRef } from "react";
import { Icone } from "./Icone";

/** Diálogo nativo: foco preso, Esc fecha. */
export function Modal({ titulo, aoFechar, children }: { titulo: string; aoFechar: () => void; children: React.ReactNode }) {
  const dialogo = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    if (!dialogo.current?.open) dialogo.current?.showModal();
  }, []);
  return (
    <dialog ref={dialogo} className="modal" onClose={aoFechar} aria-label={titulo}>
      <div className="modal-topo">
        <h2>{titulo}</h2>
        <button type="button" className="fechar" onClick={aoFechar} aria-label="Fechar">
          <Icone nome="x-lg" />
        </button>
      </div>
      {children}
    </dialog>
  );
}
