import { useState } from "react";
import { Icone, IconeAcertos, IconeDoTipo } from "./Icone";
import { Modal } from "./Modal";

/** Os três modos do app, com os textos da referência (FINAL-02, primeira experiência). */
export type Modo = "waquinha" | "rats" | "acertos";

export const MODOS: Record<Modo, { titulo: string; verbo: string; resumo: string; exemplos: string; acao: string; destino: string; arte: string; frase: string; explicacao: string; exemplo: string }> = {
  waquinha: {
    titulo: "Vaquinha",
    verbo: "Juntar",
    resumo: "Junte dinheiro com outras pessoas para realizar um objetivo.",
    exemplos: "Viagem, festa ou presente coletivo.",
    acao: "Criar Vaquinha",
    destino: "#/waquinhas/criar/waquinha",
    arte: "EDU-01-vaquinha",
    frase: "Planos grandes começam juntos.",
    explicacao: "Junte dinheiro com outras pessoas e acompanhe quanto falta para realizar um objetivo.",
    exemplo: "uma viagem entre amigos.",
  },
  rats: {
    titulo: "Rateio",
    verbo: "Dividir",
    resumo: "Registre despesas compartilhadas e descubra quanto fica para cada pessoa.",
    exemplos: "Pizza, churrasco ou viagem.",
    acao: "Criar Rateio",
    destino: "#/waquinhas/criar/rats",
    arte: "EDU-02-rateio",
    frase: "Divida os gastos, não a amizade.",
    explicacao: "Registre as despesas e deixe que o Waca faça as contas.",
    exemplo: "uma pizza entre amigos.",
  },
  acertos: {
    titulo: "Acertos",
    verbo: "Acertar",
    resumo: "Organize o que você deve e o que tem a receber.",
    exemplos: "Empréstimo entre amigos, compra parcelada ou compromisso pessoal.",
    acao: "Novo acerto",
    destino: "#/acertos/novo",
    arte: "EDU-03-acertos",
    frase: "Contas em dia. Cabeça tranquila.",
    explicacao: "Saiba o que você deve, o que tem a receber e quando.",
    exemplo: "uma compra parcelada entre conhecidos.",
  },
};

/** Ilustração da referência, com a versão menor nas telas estreitas. */
export function Ilustracao({ nome, largura, altura }: { nome: string; largura: number; altura: number }) {
  return (
    <picture>
      <source media="(max-width: 620px)" srcSet={`/ilustracoes/${nome}-mobile.webp`} />
      <img className="arte" src={`/ilustracoes/${nome}.webp`} width={largura} height={altura} alt="" decoding="async" />
    </picture>
  );
}

/** Painel de um modo: sobe de baixo no celular. `acao` leva à criação; `children` entram abaixo dela. */
export function PainelDoModo({ modo, aoFechar, aoAgir, children }: { modo: Modo; aoFechar: () => void; aoAgir: () => void; children?: React.ReactNode }) {
  const m = MODOS[modo];
  return (
    <Modal titulo={m.titulo} aoFechar={aoFechar}>
      <div className={`explicacao-modo ${modo}`}>
        <div className="explicacao-arte">
          <Ilustracao nome={m.arte} largura={640} altura={427} />
        </div>
        <div className="explicacao-texto">
          <p className="explicacao-frase">{m.frase}</p>
          <p>{m.explicacao}</p>
          <p className="explicacao-exemplo">Por exemplo, {m.exemplo}</p>
        </div>
        <button type="button" className="principal" onClick={aoAgir}>
          <Icone nome="plus-lg" /> {m.acao}
        </button>
        {children}
      </div>
    </Modal>
  );
}

/** Cartões "Juntar, dividir e acertar", com o painel explicativo de cada um. */
export function ListaDeModos({ aoEscolher }: { aoEscolher: (destino: string) => void }) {
  const [conhecendo, setConhecendo] = useState<Modo | null>(null);
  return (
    <>
      <ul className="lista-de-modos">
        {(Object.keys(MODOS) as Modo[]).map((modo) => {
          const m = MODOS[modo];
          return (
            <li key={modo} className="modo">
              <div className="modo-titulo">
                {modo === "acertos" ? <IconeAcertos /> : <IconeDoTipo tipo={modo} />}
                <h2>
                  {m.titulo} <span>· {m.verbo}</span>
                </h2>
              </div>
              <p>{m.resumo}</p>
              <p className="modo-exemplo">{m.exemplos}</p>
              <div className="modo-acoes">
                <button type="button" className="principal pequeno" onClick={() => aoEscolher(m.destino)}>
                  {m.acao}
                </button>
                <button type="button" className="discreto" onClick={() => setConhecendo(modo)}>
                  Conhecer {m.titulo}
                </button>
              </div>
            </li>
          );
        })}
      </ul>
      {conhecendo && (
        <PainelDoModo modo={conhecendo} aoFechar={() => setConhecendo(null)} aoAgir={() => aoEscolher(MODOS[conhecendo].destino)}>
          <button type="button" className="discreto bloco" onClick={() => setConhecendo(null)}>
            Voltar aos modos
          </button>
        </PainelDoModo>
      )}
    </>
  );
}
