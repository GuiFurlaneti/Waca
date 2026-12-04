import { useEffect, useRef, useState } from "react";
import { Icone } from "./Icone";

/**
 * (i) com explicação sob demanda; fecha no próprio (i), fora dele ou com Esc. A caixa se posiciona pelo ancestral
 * com `position: relative`.
 */
export function BotaoInfo({ rotulo, texto }: { rotulo: string; texto: string }) {
  const [aberta, setAberta] = useState(false);
  const caixa = useRef<HTMLSpanElement>(null);

  useEffect(() => {
    if (!aberta) return;
    const fora = (e: PointerEvent) => !caixa.current?.contains(e.target as Node) && setAberta(false);
    const tecla = (e: KeyboardEvent) => e.key === "Escape" && setAberta(false);
    document.addEventListener("pointerdown", fora);
    document.addEventListener("keydown", tecla);
    return () => {
      document.removeEventListener("pointerdown", fora);
      document.removeEventListener("keydown", tecla);
    };
  }, [aberta]);

  return (
    <span className="info-caixa" ref={caixa}>
      <button type="button" className="info" aria-label={rotulo} aria-expanded={aberta} onClick={() => setAberta(!aberta)}>
        <Icone nome="info-circle" />
      </button>
      {aberta && (
        <span className="explicacao" role="note">
          {texto}
        </span>
      )}
    </span>
  );
}
