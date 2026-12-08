import { useEffect, useState } from "react";
import { cancelarLink, conferirEmail, convidarParaRats, gerarLink, obterCabecalho, obterLink, type LinkDeConvite, type TipoDeGrupo } from "../api";
import { mensagemDe } from "../mensagens";
import { Convites } from "./Convites";
import { dataCurta, decimal, moeda } from "./Formato";
import { Icone } from "./Icone";
import { Modal } from "./Modal";

const enderecoDe = (token: string) => `${window.location.origin}/#/convite/${token}`;

/** Botão quadrado verde que abre o convite do grupo. */
export function BotaoDeConvite({ tipo, id, nome }: { tipo: TipoDeGrupo; id: string; nome: string }) {
  const [aberto, setAberto] = useState(false);
  return (
    <>
      <button type="button" className="botao-convidar" onClick={() => setAberto(true)} aria-label={`Compartilhar ${nome}`} title="Compartilhar">
        <Icone nome="share" />
      </button>
      {aberto && <ModalDeConvite tipo={tipo} id={id} nome={nome} aoFechar={() => setAberto(false)} />}
    </>
  );
}

export function ModalDeConvite({ tipo, id, nome, aoFechar }: { tipo: TipoDeGrupo; id: string; nome: string; aoFechar: () => void }) {
  return (
    <Modal titulo={`Convidar para ${nome}`} aoFechar={aoFechar}>
      <ConteudoDoConvite tipo={tipo} id={id} nome={nome} />
    </Modal>
  );
}

function ConteudoDoConvite({ tipo, id, nome }: { tipo: TipoDeGrupo; id: string; nome: string }) {
  const [link, setLink] = useState<LinkDeConvite | null | undefined>(undefined);
  const [cota, setCota] = useState("");
  const [email, setEmail] = useState("");
  const [individual, setIndividual] = useState("");
  const [cotaPadrao, setCotaPadrao] = useState("");
  const [copiado, setCopiado] = useState(false);
  const [mensagem, setMensagem] = useState<string | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);

  useEffect(() => {
    obterLink(tipo, id)
      .then(setLink)
      .catch((f) => setErro(mensagemDe(f)));
    // Sugere a cota definida na Waquinha; se não vier, a pessoa digita como antes.
    if (tipo === "waquinha") {
      obterCabecalho(tipo, id)
        .then((c) => {
          const sugerida = c.cotaPorParticipante?.replace(".", ",") ?? "";
          setCotaPadrao(sugerida);
          setCota((atual) => atual || sugerida);
        })
        .catch(() => {});
    }
  }, [tipo, id]);

  async function executar(acao: () => Promise<void>) {
    setErro(null);
    setMensagem(null);
    setOcupado(true);
    try {
      await acao();
    } catch (f) {
      setErro(mensagemDe(f));
    } finally {
      setOcupado(false);
    }
  }

  const gerar = () =>
    executar(async () => {
      setLink(await gerarLink(tipo, id, tipo === "waquinha" ? decimal(cota) : null));
      setCopiado(false);
    });

  async function copiar(token: string) {
    try {
      await navigator.clipboard.writeText(enderecoDe(token));
      setCopiado(true);
      window.setTimeout(() => setCopiado(false), 2500);
    } catch {
      setErro("Não foi possível copiar. Selecione o link e copie manualmente.");
    }
  }

  // O Waca não envia o e-mail: confere se a conta existe e abre o programa de e-mail da pessoa.
  const enviarPorEmail = (token: string) =>
    executar(async () => {
      const destino = email.trim();
      await conferirEmail(tipo, id, destino);
      const assunto = encodeURIComponent(`Convite para ${nome} no Waca`);
      const corpo = encodeURIComponent(`Entre no Waca para ver o convite:\n${enderecoDe(token)}`);
      window.location.href = `mailto:${encodeURIComponent(destino)}?subject=${assunto}&body=${corpo}`;
      setMensagem("Abrimos o seu e-mail com o link. Confira e envie.");
    });

  const precisaDeCota = tipo === "waquinha";

  return (
    <>
      <p className="apoio">Só quem já tem conta no Waca consegue aceitar. O link vale por 7 dias e pode ser cancelado.</p>
      {link === undefined && !erro && <p className="apoio">Carregando…</p>}

      {link && (
        <>
          <label htmlFor="link-endereco">Link de convite</label>
          <input id="link-endereco" readOnly value={enderecoDe(link.token)} onFocus={(e) => e.target.select()} />
          <p className="apoio">
            Válido até {dataCurta(link.expiraEm)}
            {link.cota ? ` · cota de ${moeda(link.cota)} para quem entrar` : ""} · usado {link.usos} {link.usos === 1 ? "vez" : "vezes"}
          </p>
          <button type="button" className="principal" onClick={() => void copiar(link.token)}>
            <Icone nome={copiado ? "check-lg" : "clipboard"} /> {copiado ? "Link copiado!" : "Copiar link"}
          </button>
          <label htmlFor="link-email">Enviar por e-mail (opcional)</label>
          <input id="link-email" type="email" autoComplete="off" value={email} onChange={(e) => setEmail(e.target.value)} />
          <button type="button" className="secundario" disabled={ocupado || !email.trim()} onClick={() => void enviarPorEmail(link.token)}>
            <Icone nome="envelope" /> Abrir meu e-mail
          </button>
        </>
      )}

      {link !== undefined && (
        <>
          {precisaDeCota && (
            <>
              <label htmlFor="link-cota">{link ? "Cota do novo link (R$)" : "Cota de quem entrar pelo link (R$)"}</label>
              <input id="link-cota" inputMode="decimal" placeholder="Ex.: 120,00" value={cota} onChange={(e) => setCota(e.target.value)} />
            </>
          )}
          <button type="button" className={link ? "secundario" : "principal"} disabled={ocupado || (precisaDeCota && !cota.trim())} onClick={() => void gerar()}>
            <Icone nome="link-45deg" /> {link ? "Gerar novo link (cancela o atual)" : "Gerar link"}
          </button>
          {link && (
            <button
              type="button"
              className="secundario"
              disabled={ocupado}
              onClick={() =>
                void executar(async () => {
                  await cancelarLink(tipo, id);
                  setLink(null);
                  setMensagem("Link cancelado.");
                })
              }
            >
              <Icone nome="slash-circle" /> Cancelar link
            </button>
          )}
        </>
      )}

      {mensagem && (
        <p className="dica" role="status">
          {mensagem}
        </p>
      )}
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}

      <details className="convite-individual">
        <summary>Convite individual para uma pessoa</summary>
        {tipo === "waquinha" ? (
          <Convites key={cotaPadrao} vaquinhaId={id} cotaPadrao={cotaPadrao} />
        ) : (
          <form
            noValidate
            onSubmit={(e) => {
              e.preventDefault();
              void executar(async () => {
                await convidarParaRats(id, individual.trim());
                setIndividual("");
                setMensagem("Convite enviado. A pessoa o verá ao entrar no Waca.");
              });
            }}
          >
            <label htmlFor="convite-rats">E-mail de quem já usa o Waca</label>
            <input id="convite-rats" type="email" autoComplete="off" value={individual} onChange={(e) => setIndividual(e.target.value)} />
            <button className="secundario" disabled={ocupado || !individual.trim()}>
              Convidar
            </button>
          </form>
        )}
      </details>
    </>
  );
}
