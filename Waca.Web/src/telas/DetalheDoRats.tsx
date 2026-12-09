import { useEffect, useRef, useState } from "react";
import {
  editarDespesa,
  estornarOperacao,
  listarOperacoes,
  obterRats,
  obterSituacao,
  registrarDespesa,
  urlDaFotoNoRats,
  type OperacaoDoRats,
  type Pagina,
  type Saida,
  type VisaoDoRats,
} from "../api";
import { AreaSecundaria } from "../componentes/AreaSecundaria";
import { Cabecalho } from "../componentes/Cabecalho";
import { CabecalhoDoGrupo } from "../componentes/CabecalhoDoGrupo";
import { Calendario } from "../componentes/Calendario";
import { ConvidarDaLista } from "../componentes/ConviteDoGrupo";
import { categoria, SeletorDeCategoria } from "../componentes/Categorias";
import { decimal, dia, hoje, moeda, nomeProprio, registro, saldoEmTexto } from "../componentes/Formato";
import { Icone } from "../componentes/Icone";
import { SaldoDoRats } from "../componentes/ListaDeRats";
import { GradeDeMembros } from "../componentes/GradeDeMembros";
import { Modal } from "../componentes/Modal";
import { Valor } from "../componentes/Movimento";
import { Paginacao } from "../componentes/Paginacao";
import { Pendencias } from "../componentes/Pendencias";
import { Recolhivel } from "../componentes/Recolhivel";
import { Revisao } from "../componentes/Revisao";
import { mensagemDe } from "../mensagens";

type Despesa = { descricao: string; valor: string; pagadorId: string; data: string; categoria: string; participantes: string[]; observacao: string; justificativa: string };

const TIPOS: Record<OperacaoDoRats["tipo"], { nome: string; icone: string }> = {
  despesa: { nome: "Despesa", icone: "receipt" },
  acerto: { nome: "Acerto", icone: "arrow-left-right" },
  ajuste: { nome: "Débito", icone: "sliders" },
  estorno: { nome: "Cancelamento", icone: "arrow-counterclockwise" },
  perdao: { nome: "Pendência assumida", icone: "check2-square" },
  rateio: { nome: "Pendência redistribuída", icone: "diagram-3" },
};

const despesaVazia = (v: VisaoDoRats): Despesa => ({
  descricao: "",
  valor: "",
  pagadorId: v.membros.find((m) => m.souEu)?.pessoaId ?? "",
  data: hoje(),
  categoria: "",
  participantes: v.membros.map((m) => m.pessoaId),
  observacao: "",
  justificativa: "",
});

export function DetalheDoRats({ id }: { id: string }) {
  const [rats, setRats] = useState<VisaoDoRats | null>(null);
  const [saidas, setSaidas] = useState<Saida[]>([]);
  const [operacoes, setOperacoes] = useState<Pagina<OperacaoDoRats> | null>(null);
  const [filtro, setFiltro] = useState({ busca: "", pessoa: "", de: "", ate: "", pagina: 1 });
  const [versao, setVersao] = useState(0);
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  // `id` preenchido significa correção de uma despesa existente.
  const [despesa, setDespesa] = useState<{ id: string | null; inicial: Despesa } | null>(null);
  const [detalhe, setDetalhe] = useState<OperacaoDoRats | null>(null);

  async function carregar() {
    try {
      setErro(null);
      const [v, s] = await Promise.all([obterRats(id), obterSituacao("rats", id)]);
      setRats(v);
      setSaidas(s.saidas);
      setVersao((n) => n + 1);
    } catch (f) {
      setErro(mensagemDe(f));
    }
  }

  useEffect(() => {
    void carregar();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [id]);

  useEffect(() => {
    let atual = true;
    listarOperacoes(id, filtro)
      .then((p) => atual && setOperacoes(p))
      .catch((f) => atual && setErro(mensagemDe(f)));
    return () => {
      atual = false;
    };
  }, [id, filtro, versao]);

  async function concluir(mensagem: string) {
    setDespesa(null);
    setDetalhe(null);
    setAviso(mensagem);
    await carregar();
  }

  const nome = (pessoa: string | null) => nomeProprio(rats?.membros.find((m) => m.pessoaId === pessoa)?.nome ?? saidas.find((s) => s.pessoaId === pessoa)?.nome ?? "—");
  const eu = rats?.membros.find((m) => m.souEu);
  const souCriador = rats?.souCriador ?? false;
  // O servidor decide; a tela só deixa de oferecer o que seria recusado.
  const possoLancar = souCriador || !rats?.somenteCriadorRegistra;

  function titulo(o: OperacaoDoRats) {
    switch (o.tipo) {
      case "despesa":
        return o.descricao ?? "Despesa";
      case "acerto":
        return `Acerto de ${nome(o.de)} para ${nome(o.para)}`;
      case "ajuste":
        return `Débito de ${nome(o.de)} para ${nome(o.para)}`;
      case "perdao":
        return `Pendência de ${nome(o.de)} assumida`;
      case "rateio":
        return `Pendência de ${nome(o.de)} redistribuída`;
      default:
        return o.descricao ? `Cancelamento: ${o.descricao}` : "Cancelamento de lançamento";
    }
  }

  const filtrar = (parte: Partial<typeof filtro>) => setFiltro({ ...filtro, pagina: 1, ...parte });
  const saldo = Number(eu?.saldo ?? 0);

  return (
    <main className="pagina">
      <Cabecalho />
      <p className="voltar">
        <a href="#/waquinhas">
          <Icone nome="chevron-left" /> Grupos
        </a>
      </p>
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      {rats && (
        <>
          <CabecalhoDoGrupo tipo="rats" id={id} versao={versao} aoEditar={() => void carregar()} />
          <Pendencias key={`pendencias-${versao}`} tipo="rats" grupoId={id} aoMudar={() => void carregar()} />

          {aviso && (
            <p className="dica" role="status">
              {aviso}
            </p>
          )}

          <section className={`situacao-rats ${saldo < 0 ? "deve" : ""}`} aria-labelledby="minha-situacao">
            <h2 id="minha-situacao">Minha situação</h2>
            <p>
              <span>
                <Icone nome={saldo > 0 ? "arrow-up" : saldo < 0 ? "arrow-down" : "check-lg"} /> {saldo > 0 ? "Você tem a receber" : saldo < 0 ? "Você tem a pagar" : "Parte acertada"}
              </span>
              <strong>
                <Valor chave={`saldo-${id}`} texto={moeda(String(Math.abs(saldo)))} />
              </strong>
            </p>
            <small>
              {saldo > 0 ? "Falta o grupo acertar com você." : saldo < 0 ? "Falta você acertar com o grupo." : "Nada a acertar agora."} O Waca não movimenta dinheiro.
            </small>
            {saldo !== 0 && (
              <button type="button" className="discreto" onClick={() => document.getElementById("participantes")?.scrollIntoView({ block: "start" })}>
                Ver quem falta acertar <Icone nome="chevron-down" />
              </button>
            )}
          </section>

          <section className="cartao-despesas" aria-labelledby="despesas-do-evento">
            <h2 id="despesas-do-evento">Despesas do evento</h2>
            <div className="detalhe-totais">
              <p>
                <span>Minha parte</span>
                <strong>{moeda(rats.minhaParte)}</strong>
              </p>
              <p>
                <span>Já adiantei</span>
                <strong>{moeda(rats.jaAdiantei)}</strong>
              </p>
            </div>
            <p className="despesas-total">
              <span>Total das despesas</span>
              <strong>{moeda(rats.totalDeDespesas)}</strong>
            </p>
            {rats.pagadores.length > 0 && <p className="apoio">Quem pagou · {new Intl.ListFormat("pt-BR").format(rats.pagadores.map(nome))}</p>}
            <button type="button" className="principal acao-do-grupo" disabled={!possoLancar} onClick={() => setDespesa({ id: null, inicial: despesaVazia(rats) })}>
              <Icone nome="plus-lg" /> Nova despesa
            </button>
            {!possoLancar && <p className="apoio">Neste Rateio, somente administradores registram movimentações.</p>}
          </section>

          <section className="secao" aria-labelledby="participantes">
            <h2 id="participantes">Como ficou a divisão?</h2>
            <GradeDeMembros
              tipo="rats"
              grupoId={id}
              aoMudar={() => void carregar()}
              membros={rats.membros.map((m) => ({
                ...m,
                indicador: <SaldoDoRats saldo={m.saldo} />,
                saldo: m.saldo,
                podeSair: m.pessoaId !== rats.criadorId && (m.souEu || souCriador),
              }))}
            />
            <ConvidarDaLista tipo="rats" id={id} sozinho={rats.membros.length === 1} />
          </section>

          <Recolhivel titulo="Histórico" icone="clock-history" quantidade={operacoes?.total} inicialmenteAberta>
            <details className="mais-filtros">
              <summary>
                <Icone nome="funnel" /> Filtrar
              </summary>
              <div className="filtros">
                <input type="search" aria-label="Buscar lançamento" placeholder="Buscar por título" maxLength={80} value={filtro.busca} onChange={(e) => filtrar({ busca: e.target.value })} />
                <select aria-label="Filtrar por pessoa" value={filtro.pessoa} onChange={(e) => filtrar({ pessoa: e.target.value })}>
                  <option value="">Todas as pessoas</option>
                  {rats.membros.map((m) => (
                    <option key={m.pessoaId} value={m.pessoaId}>
                      {nomeProprio(m.nome)}
                    </option>
                  ))}
                </select>
                <input type="date" aria-label="De" value={filtro.de} onChange={(e) => filtrar({ de: e.target.value })} />
                <input type="date" aria-label="Até" value={filtro.ate} onChange={(e) => filtrar({ ate: e.target.value })} />
              </div>
            </details>
            {!operacoes ? (
              <p className="apoio">Carregando…</p>
            ) : operacoes.itens.length === 0 ? (
              <p className="vazio">Nenhum lançamento.</p>
            ) : (
              <ul className="compacta">
                {operacoes.itens.map((o) => (
                  <li key={o.id}>
                    <button type="button" className="linha" onClick={() => setDetalhe(o)}>
                      <span className="icone-categoria" title={TIPOS[o.tipo].nome}>
                        <Icone nome={TIPOS[o.tipo].icone} rotulo={TIPOS[o.tipo].nome} />
                      </span>
                      <span className={o.estornada ? "riscado" : undefined}>{titulo(o)}</span>
                      <Icone nome="chevron-right" />
                    </button>
                  </li>
                ))}
              </ul>
            )}
            {operacoes && <Paginacao pagina={operacoes.pagina} total={operacoes.total} totalDePaginas={operacoes.totalDePaginas} aoMudar={(pagina) => setFiltro({ ...filtro, pagina })} />}
          </Recolhivel>

          <AreaSecundaria key={`area-${versao}`} tipo="rats" grupoId={id} />

          {despesa && (
            <Modal titulo={despesa.id ? "Corrigir despesa" : "Nova despesa"} aoFechar={() => setDespesa(null)}>
              <FormularioDeDespesa
                rats={rats}
                despesaId={despesa.id}
                inicial={despesa.inicial}
                aoCancelar={() => setDespesa(null)}
                aoSalvar={() => concluir(despesa.id ? "Despesa corrigida. A original continua no histórico." : "Despesa registrada.")}
              />
            </Modal>
          )}
          {detalhe && (
            <Modal titulo={titulo(detalhe)} aoFechar={() => setDetalhe(null)}>
              <DetalhesDaMovimentacao
                ratsId={id}
                membros={rats.membros}
                o={detalhe}
                nome={nome}
                // Decisões de pendência e lançamentos com quem já saiu não podem ser alterados.
                podeAlterar={
                  !detalhe.estornada &&
                  !["estorno", "perdao", "rateio"].includes(detalhe.tipo) &&
                  detalhe.lancamentos.every((l) => rats.membros.some((m) => m.pessoaId === l.pessoaId)) &&
                  (souCriador || (!rats.somenteCriadorRegistra && detalhe.autorId === eu?.pessoaId))
                }
                aoCorrigir={() => {
                  setDespesa({
                    id: detalhe.id,
                    inicial: {
                      descricao: detalhe.descricao ?? "",
                      valor: detalhe.valor.replace(".", ","),
                      pagadorId: detalhe.de ?? "",
                      data: detalhe.data ?? hoje(),
                      categoria: detalhe.categoria ?? "outros",
                      participantes: detalhe.parcelas.map((p) => p.pessoaId),
                      observacao: detalhe.observacao ?? "",
                      justificativa: "",
                    },
                  });
                  setDetalhe(null);
                }}
                aoCancelarLancamento={() => concluir("Lançamento cancelado. Ele continua no histórico.")}
              />
            </Modal>
          )}
        </>
      )}
    </main>
  );
}

function DetalhesDaMovimentacao({
  ratsId,
  membros,
  o,
  nome,
  podeAlterar,
  aoCorrigir,
  aoCancelarLancamento,
}: {
  ratsId: string;
  membros: VisaoDoRats["membros"];
  o: OperacaoDoRats;
  nome: (pessoa: string | null) => string;
  podeAlterar: boolean;
  aoCorrigir: () => void;
  aoCancelarLancamento: () => Promise<void>;
}) {
  const [motivo, setMotivo] = useState<string | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);

  async function cancelar() {
    setErro(null);
    setOcupado(true);
    try {
      await estornarOperacao(ratsId, o.id, motivo ?? "");
      await aoCancelarLancamento();
    } catch (f) {
      setErro(mensagemDe(f));
      setOcupado(false);
    }
  }

  const transferencia = o.tipo === "acerto" || o.tipo === "ajuste";
  const tipo = o.tipo === "despesa" ? "Nova despesa" : o.tipo === "acerto" ? "Ajuste · acerto de pagamento" : TIPOS[o.tipo].nome;
  const envolvidos = [...new Set([...o.lancamentos.map((l) => l.pessoaId), ...o.parcelas.map((p) => p.pessoaId), o.de, o.para].filter((p): p is string => !!p))];
  const foto = (pessoa: string) =>
    membros.find((m) => m.pessoaId === pessoa)?.temFoto ? (
      <img className="mov-foto" src={urlDaFotoNoRats(ratsId, pessoa)} alt="" />
    ) : (
      <span className="mov-foto" aria-hidden="true">
        <Icone nome="person" />
      </span>
    );
  const cartoes: [string, React.ReactNode][] = [
    ["Valor", moeda(o.valor)],
    [
      "Responsável",
      <>
        {foto(o.autorId)} {nome(o.autorId)}
      </>,
    ],
    [o.tipo === "despesa" ? "Data da despesa" : "Data da movimentação", o.data ? dia(o.data) : null],
    ["Registrado em", registro(o.criadaEm)],
    [o.tipo === "despesa" || o.tipo === "acerto" ? "Quem pagou" : "De", o.de ? nome(o.de) : null],
    [o.tipo === "acerto" ? "Quem recebeu" : "Para", o.para ? nome(o.para) : null],
    ["Categoria", o.tipo === "despesa" ? categoria(o.categoria).nome : null],
  ];
  const notas: [string, string | null][] = [
    ["Observação", o.observacao],
    [transferencia ? "Descrição ou justificativa" : "Justificativa", o.justificativa],
  ];

  return (
    <>
      <div className="mov-topo">
        <span className="mov-tipo">
          <Icone nome={TIPOS[o.tipo].icone} /> {tipo}
          {o.estornada ? " (cancelada)" : ""}
        </span>
        <strong className={o.estornada ? "mov-valor riscado" : "mov-valor"}>{moeda(o.valor)}</strong>
      </div>
      <dl className="mov-cartoes">
        {cartoes
          .filter(([, v]) => v)
          .map(([rotulo, v]) => (
            <div key={rotulo}>
              <dt>{rotulo}</dt>
              <dd>{v}</dd>
            </div>
          ))}
      </dl>
      <h3 className="mov-secao">Participantes e efeito nos saldos</h3>
      <ul className="mov-pessoas">
        {envolvidos.map((p) => {
          const l = o.lancamentos.find((x) => x.pessoaId === p);
          const parte = o.parcelas.find((x) => x.pessoaId === p);
          const variacao = Number(l?.variacao ?? 0);
          return (
            <li key={p} className={variacao > 0 ? "credito" : variacao < 0 ? "debito" : undefined}>
              {foto(p)}
              <span className="quem">
                <strong>{nome(p)}</strong>
                {parte && <span>Parte na divisão: {moeda(parte.valor)}</span>}
                {l && (
                  <span>
                    Saldo: {saldoEmTexto(l.saldoAnterior)} → {saldoEmTexto(l.saldoDepois)}
                  </span>
                )}
              </span>
              <span className="efeito">
                <strong>
                  {variacao > 0 ? "+" : ""}
                  {moeda(l?.variacao ?? "0")}
                </strong>
                {variacao > 0 ? "crédito" : variacao < 0 ? "débito" : "sem impacto"}
              </span>
            </li>
          );
        })}
      </ul>
      {notas
        .filter(([, v]) => v)
        .map(([rotulo, v]) => (
          <div key={rotulo} className="mov-nota">
            <Icone nome="chat-left-text" />
            <div>
              <small>{rotulo}</small>
              {v}
            </div>
          </div>
        ))}
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      {podeAlterar &&
        (motivo === null ? (
          <div className="acoes">
            {o.tipo === "despesa" && (
              <button type="button" className="secundario" onClick={aoCorrigir}>
                <Icone nome="pencil" /> Corrigir
              </button>
            )}
            <button type="button" className="secundario" onClick={() => setMotivo("")}>
              <Icone nome="slash-circle" /> Cancelar lançamento
            </button>
          </div>
        ) : (
          <div className="decisao">
            <label htmlFor="motivo">Motivo do cancelamento</label>
            <input id="motivo" maxLength={500} value={motivo} onChange={(e) => setMotivo(e.target.value)} />
            <div className="acoes">
              <button type="button" className="perigo" disabled={ocupado || !motivo.trim()} onClick={() => void cancelar()}>
                Confirmar cancelamento
              </button>
              <button type="button" className="secundario" onClick={() => setMotivo(null)}>
                Voltar
              </button>
            </div>
          </div>
        ))}
    </>
  );
}

function FormularioDeDespesa({
  rats,
  despesaId,
  inicial,
  aoSalvar,
  aoCancelar,
}: {
  rats: VisaoDoRats;
  despesaId: string | null;
  inicial: Despesa;
  aoSalvar: () => Promise<void>;
  aoCancelar: () => void;
}) {
  const [form, setForm] = useState(inicial);
  const [erro, setErro] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);
  const chave = useRef<string>(crypto.randomUUID());
  const pagadorLivre = rats.souCriador && (rats.somenteCriadorRegistra || !!despesaId);

  const [revisando, setRevisando] = useState(false);

  async function enviar(e: React.FormEvent) {
    e.preventDefault();
    setErro(null);
    // Despesa nova passa pela revisão; correção grava direto.
    if (!despesaId) setRevisando(true);
    else await gravar();
  }

  async function gravar() {
    setErro(null);
    setOcupado(true);
    const dados = { ...form, valor: decimal(form.valor), data: form.data || null };
    try {
      if (despesaId) await editarDespesa(rats.id, despesaId, dados);
      else await registrarDespesa(rats.id, dados, chave.current);
      await aoSalvar();
    } catch (f) {
      setErro(mensagemDe(f));
      setOcupado(false);
    }
  }

  if (revisando) {
    const dividida = rats.membros.filter((m) => form.participantes.includes(m.pessoaId)).map((m) => nomeProprio(m.nome));
    const pagador = rats.membros.find((m) => m.pessoaId === form.pagadorId);
    return (
      <Revisao
        titulo="Revisar despesa"
        linhas={[
          ["Título", form.descricao.trim()],
          ["Valor total", moeda(decimal(form.valor))],
          ["Quem pagou", pagador ? nomeProprio(pagador.nome) : ""],
          ["Data", form.data ? dia(form.data) : "Hoje"],
          ["Categoria", categoria(form.categoria).nome],
          ["Dividir entre", dividida.join(", ") || "Ninguém"],
          ...(form.observacao.trim() ? ([["Observações", form.observacao.trim()]] as [string, string][]) : []),
        ]}
        nota={`Divisão em partes iguais entre ${dividida.length} ${dividida.length === 1 ? "pessoa" : "pessoas"}. Nenhum dinheiro é transferido.`}
        confirmar="Confirmar despesa"
        ocupado={ocupado}
        erro={erro}
        aoConfirmar={() => void gravar()}
        aoVoltar={() => {
          setErro(null);
          setRevisando(false);
        }}
      />
    );
  }

  return (
    <form noValidate onSubmit={enviar}>
      <label htmlFor="d-descricao">Título</label>
      <input id="d-descricao" maxLength={120} value={form.descricao} onChange={(e) => setForm({ ...form, descricao: e.target.value })} />
      <label htmlFor="d-valor">Valor total (R$)</label>
      <input id="d-valor" inputMode="decimal" value={form.valor} onChange={(e) => setForm({ ...form, valor: e.target.value })} />
      <label htmlFor="d-pagador">Quem pagou</label>
      <select id="d-pagador" disabled={!pagadorLivre} value={form.pagadorId} onChange={(e) => setForm({ ...form, pagadorId: e.target.value })}>
        {rats.membros.map((m) => (
          <option key={m.pessoaId} value={m.pessoaId}>
            {nomeProprio(m.nome)}
          </option>
        ))}
      </select>
      <Calendario rotulo="Data da despesa" valor={form.data} aoMudar={(data) => setForm({ ...form, data })} />
      <SeletorDeCategoria valor={form.categoria} aoMudar={(c) => setForm({ ...form, categoria: c })} />
      <fieldset>
        <legend>Dividir entre</legend>
        {rats.membros.map((m) => (
          <label key={m.pessoaId} className="opcao">
            <input
              type="checkbox"
              checked={form.participantes.includes(m.pessoaId)}
              onChange={(e) =>
                setForm({ ...form, participantes: e.target.checked ? [...form.participantes, m.pessoaId] : form.participantes.filter((p) => p !== m.pessoaId) })
              }
            />
            {nomeProprio(m.nome)}
          </label>
        ))}
      </fieldset>
      <label htmlFor="d-obs">Observações (opcional)</label>
      <input id="d-obs" maxLength={500} value={form.observacao} onChange={(e) => setForm({ ...form, observacao: e.target.value })} />
      {despesaId && (
        <>
          <label htmlFor="d-motivo">Motivo da correção</label>
          <input id="d-motivo" maxLength={500} value={form.justificativa} onChange={(e) => setForm({ ...form, justificativa: e.target.value })} />
        </>
      )}
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      <button className="principal" disabled={ocupado || !form.descricao.trim() || !form.valor.trim() || !form.categoria}>
        {ocupado ? "Salvando…" : despesaId ? "Salvar correção" : "Revisar despesa"}
      </button>
      <button type="button" className="secundario" onClick={aoCancelar}>
        Cancelar
      </button>
    </form>
  );
}
