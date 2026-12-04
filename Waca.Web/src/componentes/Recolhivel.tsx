import { useId, useState } from "react";
import { BotaoInfo } from "./BotaoInfo";
import { Icone } from "./Icone";

/**
 * Seção que abre e fecha com animação. O conteúdo só é montado (e só então busca dados) na primeira abertura, e depois
 * permanece montado para não perder página e filtros.
 */
export function Recolhivel({
  titulo,
  icone,
  quantidade,
  inicialmenteAberta = false,
  explicacao,
  children,
}: {
  titulo: string;
  icone: string;
  quantidade?: string | number;
  inicialmenteAberta?: boolean;
  /** Texto de um (i) ao lado do cabeçalho, fora do botão que abre a seção. */
  explicacao?: string;
  children: React.ReactNode;
}) {
  const [aberta, setAberta] = useState(inicialmenteAberta);
  const [montada, setMontada] = useState(inicialmenteAberta);
  const id = useId();
  return (
    <section className={aberta ? "recolhivel aberta" : "recolhivel"}>
      <h2>
        <button
          type="button"
          aria-expanded={aberta}
          aria-controls={id}
          onClick={() => {
            setAberta(!aberta);
            setMontada(true);
          }}
        >
          <Icone nome={icone} />
          <span>{titulo}</span>
          {quantidade !== undefined && <span className="contador">{quantidade}</span>}
          <span className="seta">
            <Icone nome="chevron-down" />
          </span>
        </button>
        {explicacao && <BotaoInfo rotulo={`O que é ${titulo}?`} texto={explicacao} />}
      </h2>
      <div id={id} className="recolhivel-corpo" inert={!aberta}>
        <div>{montada && children}</div>
      </div>
    </section>
  );
}
