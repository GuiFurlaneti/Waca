import { useEffect, useState } from "react";
import { aceitarLink, verLink, type ConvitePorLink } from "../api";
import { Cabecalho } from "../componentes/Cabecalho";
import { dataCurta, moeda } from "../componentes/Formato";
import { IconeDoTipo } from "../componentes/Icone";
import { MODOS } from "../componentes/Modos";
import { mensagemDe } from "../mensagens";

const destinoDe = (c: ConvitePorLink) => (c.tipo === "rats" ? `#/rats/${c.grupoId}` : c.administro ? `#/vaquinhas/${c.grupoId}` : `#/participo/${c.grupoId}`);

/** Convite aberto por link: a pessoa já autenticada decide se aceita. Recusar não registra nada. */
export function ConviteRecebidoPorLink({ token }: { token: string }) {
  const [convite, setConvite] = useState<ConvitePorLink | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);

  useEffect(() => {
    setConvite(null);
    setErro(null);
    verLink(token)
      .then(setConvite)
      .catch((f) => setErro(mensagemDe(f)));
  }, [token]);

  async function aceitar() {
    setErro(null);
    setOcupado(true);
    try {
      window.location.hash = destinoDe(await aceitarLink(token));
    } catch (f) {
      setErro(mensagemDe(f));
      setOcupado(false);
    }
  }

  return (
    <main className="pagina">
      <Cabecalho />
      <h1>Convite</h1>
      {!convite && !erro && <p className="apoio">Carregando…</p>}
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      {convite && (
        <div className="cartao">
          <p className="apoio">
            {MODOS[convite.tipo].titulo} · {MODOS[convite.tipo].verbo}
          </p>
          <h2>
            <IconeDoTipo tipo={convite.tipo} /> {convite.nomeDoGrupo}
          </h2>
          <p className="apoio">
            {convite.tipo === "rats" ? "Despesas divididas" : "Dinheiro para um plano"} · convite válido até {dataCurta(convite.expiraEm)}
          </p>
          {convite.cota && (
            <p>
              Cota combinada: <strong>{moeda(convite.cota)}</strong>
            </p>
          )}
          {!convite.jaParticipo && <p className="apoio">Aceitar coloca você no grupo. Nada é pago nem registrado automaticamente.</p>}
          {convite.jaParticipo ? (
            <>
              <p className="dica">Você já faz parte deste grupo.</p>
              <a className="principal" href={destinoDe(convite)}>
                Abrir
              </a>
            </>
          ) : (
            <>
              <button className="principal" disabled={ocupado} onClick={() => void aceitar()}>
                {ocupado ? "Entrando…" : "Aceitar e participar"}
              </button>
              <button className="secundario" onClick={() => (window.location.hash = "#/")}>
                Recusar
              </button>
            </>
          )}
        </div>
      )}
      {erro && !convite && (
        <>
          <p className="apoio">Confira se está usando a conta convidada. Se você esperava um convite, peça um novo a quem organiza.</p>
          <a href="#/">Ir para o início</a>
        </>
      )}
    </main>
  );
}
