import { useEffect, useRef } from "react";
import { useTituloDoModal } from "./Modal";

/** Conferência antes de confirmar (FINAL-02): o que será gravado, "Confirmar" e "Voltar ao formulário". */
export function Revisao({
  titulo,
  linhas,
  nota,
  confirmar,
  ocupado,
  erro,
  aoConfirmar,
  aoVoltar,
  children,
}: {
  titulo?: string;
  linhas: [string, string][];
  nota: string;
  confirmar: string;
  ocupado: boolean;
  erro: string | null;
  aoConfirmar: () => void;
  aoVoltar: () => void;
  children?: React.ReactNode;
}) {
  const caixa = useRef<HTMLDivElement>(null);
  useTituloDoModal(titulo);
  useEffect(() => caixa.current?.focus(), []);

  return (
    <div className="revisao" ref={caixa} tabIndex={-1}>
      <dl>
        {linhas.map(([rotulo, valor]) => (
          <div key={rotulo}>
            <dt>{rotulo}</dt>
            <dd>{valor}</dd>
          </div>
        ))}
      </dl>
      {children}
      <p className="revisao-nota">{nota}</p>
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      <button type="button" className="principal" disabled={ocupado} onClick={aoConfirmar}>
        {ocupado ? "Salvando…" : confirmar}
      </button>
      <button type="button" className="secundario" disabled={ocupado} onClick={aoVoltar}>
        Voltar ao formulário
      </button>
    </div>
  );
}
