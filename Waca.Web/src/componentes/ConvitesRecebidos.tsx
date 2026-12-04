import { useEffect, useState } from "react";
import { aceitarConvite, listarConvitesRecebidos, recusarConvite, type ConviteRecebido } from "../api";
import { mensagemDe } from "../mensagens";
import { dataCurta, moeda } from "./Formato";

/**
 * Convites pendentes dirigidos ao e-mail da sessão. O convidado só chega aqui depois de entrar com o código enviado
 * ao próprio e-mail; nada de outras pessoas é exibido antes do aceite.
 */
export function ConvitesRecebidos({ aoMudar }: { aoMudar: () => void }) {
  const [itens, setItens] = useState<ConviteRecebido[] | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [decidindo, setDecidindo] = useState<{ id: string; acao: "aceitar" | "recusar" } | null>(null);
  const [trabalhando, setTrabalhando] = useState(false);

  async function carregar() {
    try {
      setItens(await listarConvitesRecebidos());
    } catch (falha) {
      setErro(mensagemDe(falha));
    }
  }

  useEffect(() => {
    void carregar();
  }, []);

  async function decidir() {
    if (!decidindo) return;
    setErro(null);
    setTrabalhando(true);
    try {
      if (decidindo.acao === "aceitar") await aceitarConvite(decidindo.id);
      else await recusarConvite(decidindo.id);
      setDecidindo(null);
      await carregar();
      aoMudar();
    } catch (falha) {
      setErro(mensagemDe(falha));
      setDecidindo(null);
      await carregar();
    } finally {
      setTrabalhando(false);
    }
  }

  if (itens === null || (itens.length === 0 && !erro)) return null;

  return (
    <section className="secao destaque" aria-labelledby="recebidos">
      <h2 id="recebidos">Convites para você</h2>
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      <ul className="lista">
        {itens.map((c) => (
          <li key={c.id} className="item convite">
            <strong>{c.nomeDaVaquinha}</strong>
            <span className="apoio">Você foi convidado a participar. Cota proposta:</span>
            <span className="valor">{moeda(c.cota)}</span>
            <span className="apoio">Válido até {dataCurta(c.expiraEm)}</span>
            {decidindo?.id === c.id ? (
              <div className="acoes" role="group" aria-label={`Confirmar ${decidindo.acao} o convite`}>
                <button className="principal pequeno" disabled={trabalhando} onClick={() => void decidir()}>
                  {decidindo.acao === "aceitar" ? `Confirmar: participar com ${moeda(c.cota)}` : "Confirmar recusa"}
                </button>
                <button className="secundario" disabled={trabalhando} onClick={() => setDecidindo(null)}>
                  Voltar
                </button>
              </div>
            ) : (
              <div className="acoes">
                <button className="principal pequeno" onClick={() => setDecidindo({ id: c.id, acao: "aceitar" })}>
                  Aceitar
                </button>
                <button className="secundario" onClick={() => setDecidindo({ id: c.id, acao: "recusar" })}>
                  Recusar
                </button>
              </div>
            )}
          </li>
        ))}
      </ul>
    </section>
  );
}
