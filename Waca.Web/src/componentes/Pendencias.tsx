import { useEffect, useState } from "react";
import { decidirPendencia, obterSituacao, registrarSaida, type Pendencia, type SituacaoDoGrupo, type TipoDeGrupo } from "../api";
import { mensagemDe } from "../mensagens";
import { dataHora, moeda, nomeProprio } from "./Formato";
import { Icone } from "./Icone";
import { Modal } from "./Modal";

/** Botão de sair (a própria pessoa) ou remover (criador), com observação e confirmação. */
export function BotaoDeSaida({
  tipo,
  grupoId,
  pessoaId,
  nome,
  souEu,
  aoSair,
}: {
  tipo: TipoDeGrupo;
  grupoId: string;
  pessoaId: string;
  nome: string;
  souEu: boolean;
  aoSair: () => void;
}) {
  const [aberto, setAberto] = useState(false);
  const [observacao, setObservacao] = useState("");
  const [erro, setErro] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);
  const titulo = souEu ? "Sair do grupo" : `Remover ${nome}`;

  async function confirmar(e: React.FormEvent) {
    e.preventDefault();
    setErro(null);
    setOcupado(true);
    try {
      await registrarSaida(tipo, grupoId, pessoaId, observacao.trim());
      setAberto(false);
      if (souEu) window.location.hash = "#/waquinhas";
      else aoSair();
    } catch (f) {
      setErro(mensagemDe(f));
    } finally {
      setOcupado(false);
    }
  }

  return (
    <>
      <div className="acoes">
        <button type="button" className="secundario" onClick={() => setAberto(true)}>
          <Icone nome={souEu ? "box-arrow-right" : "person-dash"} /> {souEu ? "Sair do grupo" : "Remover"}
        </button>
      </div>
      {aberto && (
        <Modal titulo={titulo} aoFechar={() => setAberto(false)}>
          <form onSubmit={confirmar} noValidate>
            <p className="apoio">
              Os lançamentos já feitos continuam no histórico. Havendo dívida, ela vira uma pendência para o criador do grupo decidir.
              {tipo === "rats" ? " Quem tem valor a receber precisa acertar antes." : ""}
            </p>
            <label htmlFor="saida-obs">Observação (opcional)</label>
            <textarea id="saida-obs" rows={3} maxLength={500} value={observacao} onChange={(e) => setObservacao(e.target.value)} />
            {erro && (
              <p className="erro" role="alert">
                {erro}
              </p>
            )}
            <button className="perigo" disabled={ocupado}>
              {ocupado ? "Salvando…" : souEu ? "Confirmar saída" : "Confirmar remoção"}
            </button>
          </form>
        </Modal>
      )}
    </>
  );
}

const saidaDe = (p: Pendencia) => (p.voluntaria ? "saiu do grupo" : "foi removido do grupo");

/** Alertas das pendências em aberto. Só aparece quando há o que decidir. */
export function Pendencias({ tipo, grupoId, aoMudar }: { tipo: TipoDeGrupo; grupoId: string; aoMudar: () => void }) {
  const [dados, setDados] = useState<SituacaoDoGrupo | null>(null);
  const [aberta, setAberta] = useState<string | null>(null);
  const [erro, setErro] = useState<string | null>(null);

  const carregar = () =>
    obterSituacao(tipo, grupoId)
      .then(setDados)
      .catch((f) => setErro(mensagemDe(f)));

  useEffect(() => {
    void carregar();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [tipo, grupoId]);

  if (erro) return <p className="erro">{erro}</p>;
  if (!dados) return null;

  const emAberto = dados.pendencias.filter((p) => !p.decisao);
  const escolhida = dados.pendencias.find((p) => p.id === aberta);

  return (
    <>
      {emAberto.map((p) => (
        <div key={p.id} className="alerta" role="alert">
          <span className="alerta-icone">
            <Icone nome="exclamation-triangle" />
          </span>
          <div>
            <strong>Pendência de {moeda(p.valor)}</strong>
            <span>
              {nomeProprio(p.nome)} {saidaDe(p)} devendo.
            </span>
          </div>
          <button type="button" onClick={() => setAberta(p.id)}>
            Ver detalhes
          </button>
        </div>
      ))}

      {escolhida && (
        <Modal titulo={`Pendência de ${escolhida.nome}`} aoFechar={() => setAberta(null)}>
          <DetalhesDaPendencia
            tipo={tipo}
            grupoId={grupoId}
            pendencia={escolhida}
            souCriador={dados.souCriador}
            aoDecidir={async () => {
              setAberta(null);
              await carregar();
              aoMudar();
            }}
          />
        </Modal>
      )}
    </>
  );
}

export function DetalhesDaPendencia({
  tipo,
  grupoId,
  pendencia: p,
  souCriador,
  aoDecidir,
}: {
  tipo: TipoDeGrupo;
  grupoId: string;
  pendencia: Pendencia;
  souCriador: boolean;
  aoDecidir: () => Promise<void>;
}) {
  const [decisao, setDecisao] = useState<"ignorada" | "redistribuida" | null>(null);
  const [observacao, setObservacao] = useState("");
  const [erro, setErro] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);

  const opcoes = [
    {
      valor: "ignorada" as const,
      titulo: "Assumir o valor (ignorar)",
      texto: tipo === "rats" ? "O valor é abatido, na proporção, de quem tem a receber." : "O valor deixa de ser cobrado; nada muda para os demais.",
    },
    { valor: "redistribuida" as const, titulo: "Dividir entre os participantes", texto: "O valor é dividido igualmente entre quem continua no grupo." },
  ];

  async function confirmar() {
    if (!decisao) return;
    setErro(null);
    setOcupado(true);
    try {
      await decidirPendencia(tipo, grupoId, p.id, decisao, observacao.trim());
      await aoDecidir();
    } catch (f) {
      setErro(mensagemDe(f));
    } finally {
      setOcupado(false);
    }
  }

  return (
    <>
      <p className="valor grande">{moeda(p.valor)}</p>
      <p className="apoio">
        {p.nome} {saidaDe(p)} em {dataHora(p.criadaEm)}.
      </p>
      {p.observacaoDaSaida && <p className="apoio">Observação da saída: {p.observacaoDaSaida}</p>}

      {p.decisao ? (
        <>
          <p>
            <strong>{p.decisao === "ignorada" ? "Valor assumido (ignorado)" : "Valor redistribuído"}</strong> por {p.decididaPorNome} em{" "}
            {p.decididaEm ? dataHora(p.decididaEm) : ""}.
          </p>
          {p.observacaoDaDecisao && <p className="apoio">Observação: {p.observacaoDaDecisao}</p>}
          {p.partes.length > 0 && (
            <ul className="nomes">
              {p.partes.map((x, i) => (
                <li key={i}>
                  {x.nome}: {moeda(x.valor)}
                </li>
              ))}
            </ul>
          )}
        </>
      ) : !souCriador ? (
        <p className="dica">Somente administradores do grupo decidem o que fazer com esta pendência.</p>
      ) : (
        <>
          <fieldset>
            <legend>O que fazer?</legend>
            {opcoes.map((o) => (
              <label key={o.valor} className={decisao === o.valor ? "escolha marcada" : "escolha"}>
                <input type="radio" name="decisao" checked={decisao === o.valor} onChange={() => setDecisao(o.valor)} />
                <span>
                  <strong>{o.titulo}</strong>
                  <small>{o.texto}</small>
                </span>
              </label>
            ))}
          </fieldset>
          <label htmlFor="decisao-obs">Observação (opcional)</label>
          <textarea id="decisao-obs" rows={3} maxLength={500} value={observacao} onChange={(e) => setObservacao(e.target.value)} />
          <p className="apoio">A decisão é definitiva e fica no histórico.</p>
          {erro && (
            <p className="erro" role="alert">
              {erro}
            </p>
          )}
          <button type="button" className="principal" disabled={!decisao || ocupado} onClick={() => void confirmar()}>
            {ocupado ? "Salvando…" : "Confirmar decisão"}
          </button>
        </>
      )}
    </>
  );
}
