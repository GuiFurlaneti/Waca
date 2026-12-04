import { Icone } from "./Icone";
import { useEffect, useState } from "react";
import type { EventoDoHistorico, Pagina, TipoDeEvento } from "../api";
import { Paginacao } from "./Paginacao";
import { mensagemDe } from "../mensagens";
import { dataHora, moeda, nomeProprio } from "./Formato";

/** Frase de cada fato. O ícone acompanha o texto, nunca o substitui. */
const FATOS: Record<TipoDeEvento, { icone: string; frase: (e: EventoDoHistorico, doOrganizador: boolean) => string }> = {
  pagamentoExcluido: { icone: "trash", frase: (e, org) => `Pagamento de ${moeda(e.valor ?? "0")} ${org ? `de ${e.participante} ` : ""}excluído` },
  saidaVoluntaria: { icone: "box-arrow-right", frase: (e) => `${e.participante} saiu do grupo` },
  membroRemovido: { icone: "person-dash", frase: (e) => `${e.participante} foi removido do grupo` },
  pendenciaIgnorada: { icone: "check2-square", frase: (e) => `Pendência de ${moeda(e.valor ?? "0")} de ${e.participante} assumida (ignorada)` },
  pendenciaRedistribuida: { icone: "diagram-3", frase: (e) => `Pendência de ${moeda(e.valor ?? "0")} de ${e.participante} redistribuída` },
  conviteEmitido: { icone: "envelope", frase: (e) => `Convite para ${e.participante}, com cota de ${moeda(e.valor ?? "0")}` },
  conviteAceito: { icone: "check-circle", frase: (e) => `${e.participante} aceitou o convite` },
  conviteRecusado: { icone: "x-circle", frase: (e) => `${e.participante} recusou o convite` },
  conviteRevogado: { icone: "slash-circle", frase: (e) => `Convite de ${e.participante} cancelado` },
  pagamentoRegistrado: { icone: "cash-coin", frase: (e, org) => `Pagamento de ${moeda(e.valor ?? "0")} ${org ? `de ${e.participante} ` : ""}registrado` },
  participacaoAtivada: { icone: "person-check", frase: (e) => `Você passou a participar, com cota de ${moeda(e.valor ?? "0")}` },
  pagamentoDeclarado: {
    icone: "hourglass-split",
    frase: (e, org) => `${org ? `${e.participante} declarou` : "Você declarou"} um pagamento de ${moeda(e.valor ?? "0")}`,
  },
  pagamentoConfirmado: {
    icone: "check-circle",
    frase: (e, org) => `Pagamento de ${moeda(e.valor ?? "0")} ${org ? `de ${e.participante} ` : ""}confirmado`,
  },
  cotaAlterada: {
    icone: "pencil",
    frase: (e, org) =>
      `${org ? `Cota de ${e.participante}` : "Sua cota"} alterada de ${moeda(e.valorAnterior ?? "0")} para ${moeda(e.valor ?? "0")}`,
  },
  pagamentoRecusado: {
    icone: "slash-circle",
    frase: (e, org) => `Pagamento de ${moeda(e.valor ?? "0")} ${org ? `de ${e.participante} ` : ""}recusado`,
  },
};

/**
 * Linha do tempo sob demanda. O servidor decide o que cada papel pode ver: o organizador acompanha a vaquinha toda;
 * o participante só vê fatos da própria participação.
 */
export function Historico({ buscar, doOrganizador }: { buscar: (pagina: number) => Promise<Pagina<EventoDoHistorico>>; doOrganizador: boolean }) {
  const [eventos, setEventos] = useState<Pagina<EventoDoHistorico> | null>(null);
  const [erro, setErro] = useState<string | null>(null);

  async function carregar(pagina = eventos?.pagina ?? 1) {
    setErro(null);
    try {
      setEventos(await buscar(pagina));
    } catch (falha) {
      setErro(mensagemDe(falha));
    }
  }

  useEffect(() => {
    void carregar(1);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  if (erro)
    return (
      <div role="alert">
        <p className="erro">{erro}</p>
        <button className="secundario" onClick={() => void carregar()}>
          Tentar de novo
        </button>
      </div>
    );
  if (eventos === null) return <p className="apoio">Carregando…</p>;
  if (eventos.total === 0) return <p className="vazio">Nada aconteceu ainda.</p>;

  return (
    <>
          <ol className="linha-do-tempo">
            {eventos.itens.map((e, i) => (
              <li key={i}>
                <span className="icone" aria-hidden="true">
                  <Icone nome={FATOS[e.tipo].icone} />
                </span>
                <div>
                  <span>{FATOS[e.tipo].frase({ ...e, participante: nomeProprio(e.participante) }, doOrganizador)}</span>
                  {e.motivo && (
                    <span className="apoio">
                      {" "}
                      <strong>{e.tipo.startsWith("pendencia") || e.tipo === "saidaVoluntaria" || e.tipo === "membroRemovido" ? "Observação:" : "Motivo:"}</strong> {e.motivo}
                    </span>
                  )}
                  <span className="apoio quando">{dataHora(e.quando)}</span>
                </div>
              </li>
            ))}
          </ol>
          <Paginacao pagina={eventos.pagina} total={eventos.total} totalDePaginas={eventos.totalDePaginas} aoMudar={(p) => void carregar(p)} />
    </>
  );
}
