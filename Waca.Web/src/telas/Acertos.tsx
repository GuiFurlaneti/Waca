import { useEffect, useRef, useState } from "react";
import { baixarAcerto, cancelarPagamentoDoAcerto, criarAcerto, editarAcerto, editarParcelamento, excluirAcerto, excluirParcelamento, listarAcertos, listarPagamentosDoAcerto, listarParcelas, obterAcerto, registrarPagamentoDoAcerto, type Acerto, type FiltroDeAcertos, type FrequenciaDeAcerto, type PagamentoDeAcerto, type PedidoDeAcerto, type VisaoDosAcertos } from "../api";
import { Cabecalho } from "../componentes/Cabecalho";
import { Calendario } from "../componentes/Calendario";
import { categoria, IconeDaCategoria, SeletorDeCategoria } from "../componentes/Categorias";
import { dia, hoje, moeda, registro, valorEmReais } from "../componentes/Formato";
import { Icone, IconeAcertos } from "../componentes/Icone";
import { Modal } from "../componentes/Modal";
import { Paginacao } from "../componentes/Paginacao";
import { mensagemDe } from "../mensagens";

const ABAS: { valor: FiltroDeAcertos; texto: string }[] = [
  { valor: "todos", texto: "Todos" },
  { valor: "receber", texto: "A receber" },
  { valor: "pagar", texto: "A pagar" },
  { valor: "baixados", texto: "Baixados" },
];

const rotuloDoTipo = (a: Acerto) => (a.tipo === "receber" ? "A receber" : "A pagar");
const somar = (valores: string[]) => String(valores.reduce((s, v) => s + Math.round(Number(v) * 100), 0) / 100);
const progresso = (a: Acerto) => `${a.compromisso!.quitadas}/${a.compromisso!.parcelas} parcelas quitadas`;
const jaPago = (a: Acerto) => (a.tipo === "receber" ? "Recebido" : "Pago");
const situacao = (a: Acerto) => (a.baixadoEm ? "Paga" : Number(a.pago) > 0 ? "Parcialmente paga" : "Em aberto");

const FREQUENCIAS: { valor: FrequenciaDeAcerto; nome: string; entre: string }[] = [
  { valor: "avista", nome: "À vista", entre: "" },
  { valor: "mensal", nome: "Mensal", entre: "mensais" },
  { valor: "bimestral", nome: "Bimestral", entre: "bimestrais" },
  { valor: "trimestral", nome: "Trimestral", entre: "trimestrais" },
  { valor: "semestral", nome: "Semestral", entre: "semestrais" },
  { valor: "anual", nome: "Anual", entre: "anuais" },
  { valor: "personalizado", nome: "Personalizado", entre: "" },
];

type Janela =
  | { tipo: "novo" }
  | { tipo: "editar" | "detalhes" | "baixar" | "parcial" | "excluir"; acerto: Acerto }
  | { tipo: "cancelar"; acerto: Acerto; pagamento: PagamentoDeAcerto };

/** Pendências individuais da própria pessoa, sem relação com Waquinhas ou Rats. Os totais vêm do servidor. */
export function Acertos({ abrir }: { abrir?: string }) {
  const [filtro, setFiltro] = useState<{ aba: FiltroDeAcertos; pagina: number; tamanho: number }>({ aba: "todos", pagina: 1, tamanho: 10 });
  const [dados, setDados] = useState<VisaoDosAcertos | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [janela, setJanela] = useState<Janela | null>(null);
  const [versao, setVersao] = useState(0);

  // Veio da lista de grupos: abre os detalhes deste acerto.
  useEffect(() => {
    if (!abrir) return;
    let atual = true;
    obterAcerto(abrir)
      .then((acerto) => atual && setJanela({ tipo: "detalhes", acerto }))
      .catch((f) => atual && setAviso(mensagemDe(f)));
    return () => {
      atual = false;
    };
  }, [abrir]);

  useEffect(() => {
    let atual = true;
    listarAcertos(filtro.aba, filtro.pagina, filtro.tamanho)
      .then((d) => {
        if (!atual) return;
        // A página ficou vazia depois de uma baixa ou exclusão: volta uma.
        if (d.itens.length === 0 && filtro.pagina > 1) {
          setFiltro({ ...filtro, pagina: filtro.pagina - 1 });
          return;
        }
        setErro(null);
        setDados(d);
      })
      .catch((f) => atual && setErro(mensagemDe(f)));
    return () => {
      atual = false;
    };
  }, [filtro, versao]);

  /** Com `voltarPara`, a ação foi feita de dentro dos detalhes: eles reabrem já atualizados. */
  const [origem, setOrigem] = useState<Acerto | null>(null);
  const fechar = () => {
    setJanela(origem ? { tipo: "detalhes", acerto: origem } : null);
    setOrigem(null);
  };

  function concluir(mensagem: string) {
    fechar();
    setAviso(mensagem);
    setVersao((v) => v + 1);
  }

  /** Depois de editar ou excluir, o que os detalhes mostravam deixa de valer: volta para a lista. */
  function encerrar(mensagem: string) {
    setOrigem(null);
    setJanela(null);
    setAviso(mensagem);
    setVersao((v) => v + 1);
  }

  function verDetalhes(acerto: Acerto) {
    setAviso(null);
    setJanela({ tipo: "detalhes", acerto });
  }

  const liquido = Number(dados?.liquido ?? 0);

  return (
    <main className="pagina">
      <Cabecalho />
      <h1 className="titulo-acertos">
        <IconeAcertos /> Acertos
      </h1>
      <p className="apoio">Quem deve a você e a quem você deve, fora de Waquinhas e Rats. Só você vê estes registros.</p>

      {dados && (
        <div className="totais-acertos">
          <div className="receber">
            <span>
              <Icone nome="arrow-down-left" /> Tenho a receber
            </span>
            <strong>{moeda(dados.aReceber)}</strong>
          </div>
          <div className="pagar">
            <span>
              <Icone nome="arrow-up-right" /> Tenho a pagar
            </span>
            <strong>{moeda(dados.aPagar)}</strong>
          </div>
          <div>
            <span>
              <Icone nome="calculator" /> Saldo líquido
            </span>
            <strong className={liquido > 0 ? "em-dia" : liquido < 0 ? "devendo" : undefined}>{moeda(dados.liquido)}</strong>
          </div>
        </div>
      )}

      <button type="button" className="principal" onClick={() => setJanela({ tipo: "novo" })}>
        <Icone nome="plus-lg" /> Novo acerto
      </button>
      {aviso && (
        <p className="dica" role="status">
          {aviso}
        </p>
      )}

      <div className="abas" role="group" aria-label="Filtrar acertos">
        {ABAS.map((a) => (
          <button
            key={a.valor}
            type="button"
            aria-pressed={filtro.aba === a.valor}
            onClick={() => {
              setDados(null);
              setFiltro({ ...filtro, aba: a.valor, pagina: 1 });
            }}
          >
            {a.texto}
          </button>
        ))}
      </div>
      <div className="filtros">
        <select
          aria-label="Itens por página"
          value={filtro.tamanho}
          onChange={(e) => {
            setDados(null);
            setFiltro({ ...filtro, tamanho: Number(e.target.value), pagina: 1 });
          }}
        >
          {[10, 15, 20].map((n) => (
            <option key={n} value={n}>
              {n} por página
            </option>
          ))}
        </select>
      </div>
      {filtro.aba === "baixados" && <p className="apoio">Histórico: da baixa mais recente para a mais antiga.</p>}

      {erro ? (
        <div role="alert">
          <p className="erro">{erro}</p>
          <button className="secundario" onClick={() => setVersao((v) => v + 1)}>
            Tentar de novo
          </button>
        </div>
      ) : !dados ? (
        <p className="apoio" aria-busy="true">
          Carregando…
        </p>
      ) : dados.itens.length === 0 ? (
        <p className="vazio">{filtro.aba === "baixados" ? "Nenhum acerto baixado." : "Nenhum acerto aqui."}</p>
      ) : (
        <ul className="acertos">
          {dados.itens.map((a) => (
            <li key={a.parcelamentoId ?? a.id}>
              <button type="button" className="acerto-linha" onClick={() => verDetalhes(a)}>
                <IconeDaCategoria codigo={a.categoria} />
                <span className="acerto-corpo">
                  <strong>{a.nome}</strong>
                  <span className="apoio">{a.descricao.length > 60 ? `${a.descricao.slice(0, 60)}…` : a.descricao}</span>
                  {a.compromisso ? (
                    <>
                      <span className="apoio">
                        {progresso(a)} · {categoria(a.categoria).nome}
                      </span>
                      <span className="apoio">
                        {jaPago(a)} {moeda(a.compromisso.pago)} · Falta {moeda(a.compromisso.restante)}
                      </span>
                      <span className="apoio">
                        {a.baixadoEm ? `Quitado em ${registro(a.baixadoEm)}` : `Próximo vencimento ${dia(a.data)} (${a.parcela}/${a.parcelas})`}
                      </span>
                    </>
                  ) : (
                    <>
                      <span className="apoio">
                        {dia(a.data)} · {categoria(a.categoria).nome} · {a.baixadoEm ? `Baixado em ${registro(a.baixadoEm)}` : situacao(a) === "Em aberto" ? "Em aberto" : "Parcialmente pago"}
                      </span>
                      {!a.baixadoEm && Number(a.pago) > 0 && (
                        <span className="apoio">
                          {jaPago(a)} {moeda(a.pago)} · Falta {moeda(a.restante)}
                        </span>
                      )}
                    </>
                  )}
                </span>
                <span className="acerto-valor">
                  <strong>{moeda(a.compromisso?.total ?? a.valor)}</strong>
                  <span className={`selo-acerto ${a.baixadoEm ? "baixado" : a.tipo}`}>{rotuloDoTipo(a)}</span>
                </span>
              </button>
              {a.compromisso && (
                <div className="acoes">
                  <button type="button" className="secundario" onClick={() => verDetalhes(a)}>
                    <Icone nome="list-ul" /> Ver parcelas
                  </button>
                </div>
              )}
              {!a.compromisso && !a.baixadoEm && (
                <div className="acoes">
                  <button type="button" className="secundario" onClick={() => setJanela({ tipo: "parcial", acerto: a })}>
                    <Icone nome="cash-coin" /> Registrar pagamento parcial
                  </button>
                  <button type="button" className="secundario" onClick={() => setJanela({ tipo: "baixar", acerto: a })}>
                    <Icone nome="check2-circle" /> Dar baixa
                  </button>
                  <button type="button" className="secundario" onClick={() => setJanela({ tipo: "editar", acerto: a })}>
                    <Icone nome="pencil" /> Editar
                  </button>
                  <button type="button" className="secundario" onClick={() => setJanela({ tipo: "excluir", acerto: a })}>
                    <Icone nome="trash" /> Excluir
                  </button>
                </div>
              )}
            </li>
          ))}
        </ul>
      )}
      {dados && <Paginacao pagina={dados.pagina} total={dados.total} totalDePaginas={dados.totalDePaginas} aoMudar={(pagina) => setFiltro({ ...filtro, pagina })} />}

      {(janela?.tipo === "novo" || janela?.tipo === "editar") && (
        <Modal titulo={janela.tipo === "novo" ? "Novo acerto" : "Editar acerto"} aoFechar={fechar}>
          <Formulario
            acerto={janela.tipo === "editar" ? janela.acerto : null}
            aoCancelar={fechar}
            aoSalvar={() => encerrar(janela.tipo === "novo" ? "Acerto registrado." : "Acerto atualizado.")}
          />
        </Modal>
      )}
      {janela?.tipo === "detalhes" && (
        <Modal
          titulo={janela.acerto.nome}
          aoFechar={() => {
            setJanela(null);
            // Fechado, recarregar a página não deve reabrir o mesmo acerto.
            if (abrir) window.history.replaceState(null, "", "#/acertos");
          }}
        >
          {aviso && (
            <p className="dica" role="status">
              {aviso}
            </p>
          )}
          <Detalhes
            acerto={janela.acerto}
            versao={versao}
            abrir={(proxima) => {
              setOrigem(janela.acerto);
              setJanela(proxima);
            }}
          />
        </Modal>
      )}
      {janela?.tipo === "excluir" && janela.acerto.parcelamentoId && (
        <Modal titulo="Excluir parcela" aoFechar={fechar}>
          <ExcluirParcela
            acerto={janela.acerto}
            aoConcluir={encerrar}
            aoCancelar={fechar}
          />
        </Modal>
      )}
      {janela?.tipo === "parcial" && (
        <Modal titulo="Registrar pagamento parcial" aoFechar={fechar}>
          <PagamentoParcial acerto={janela.acerto} aoSalvar={() => concluir("Pagamento registrado.")} aoCancelar={fechar} />
        </Modal>
      )}
      {janela?.tipo === "cancelar" && (
        <Modal titulo="Cancelar pagamento" aoFechar={fechar}>
          <Confirmacao
            texto={`Cancelar o pagamento de ${moeda(janela.pagamento.valor)} de ${dia(janela.pagamento.data)}? Ele continua no histórico, marcado como cancelado, e o valor volta a ficar em aberto.`}
            rotulo="Confirmar cancelamento"
            perigo
            acao={async () => {
              await cancelarPagamentoDoAcerto(janela.acerto.id, janela.pagamento.id);
              concluir("Pagamento cancelado.");
            }}
            aoCancelar={fechar}
          />
        </Modal>
      )}
      {(janela?.tipo === "baixar" || (janela?.tipo === "excluir" && !janela.acerto.parcelamentoId)) && (
        <Modal titulo={janela.tipo === "baixar" ? "Dar baixa" : "Excluir acerto"} aoFechar={fechar}>
          <Confirmacao
            texto={
              janela.tipo === "baixar"
                ? `Confirmar que "${janela.acerto.descricao}"${janela.acerto.parcela ? `, parcela ${janela.acerto.parcela}/${janela.acerto.parcelas},` : ""} (${janela.acerto.nome}) foi quitado? Será registrado o que falta, ${moeda(janela.acerto.restante)}. O registro sai dos totais e fica no histórico.`
                : `Excluir "${janela.acerto.descricao}" (${moeda(janela.acerto.valor)}, ${janela.acerto.nome})? Ele sai das listas, do histórico e dos totais.`
            }
            rotulo={janela.tipo === "baixar" ? "Confirmar baixa" : "Confirmar exclusão"}
            perigo={janela.tipo === "excluir"}
            acao={async () => {
              if (janela.tipo === "baixar") await baixarAcerto(janela.acerto.id);
              else await excluirAcerto(janela.acerto.id);
              if (janela.tipo === "baixar") concluir("Baixa registrada.");
              else encerrar("Acerto excluído.");
            }}
            aoCancelar={fechar}
          />
        </Modal>
      )}
    </main>
  );
}

/** Um acerto avulso, ou o carnê inteiro com cada parcela e seus movimentos. */
function Detalhes({ acerto: a, versao, abrir }: { acerto: Acerto; versao: number; abrir: (janela: Janela) => void }) {
  const [parcelas, setParcelas] = useState<Acerto[] | null>(null);
  const [atual, setAtual] = useState(a);
  const [erro, setErro] = useState<string | null>(null);

  useEffect(() => {
    let vigente = true;
    // A janela recebe o item como estava na lista; aqui os números são buscados de novo.
    const busca = a.parcelamentoId
      ? listarParcelas(a.parcelamentoId).then((itens) => vigente && setParcelas(itens))
      : listarPagamentosDoAcerto(a.id).then((itens) => {
          if (!vigente) return;
          const pago = somar(itens.filter((p) => !p.canceladoEm).map((p) => p.valor));
          // Baixas antigas não têm movimento: valem pelo valor inteiro.
          const quitado = itens.length === 0 ? Boolean(a.baixadoEm) : Number(pago) >= Number(a.valor);
          setAtual({
            ...a,
            pago: quitado ? a.valor : pago,
            restante: quitado ? "0" : String((Math.round(Number(a.valor) * 100) - Math.round(Number(pago) * 100)) / 100),
            baixadoEm: quitado ? (a.baixadoEm ?? itens.filter((p) => !p.canceladoEm).at(-1)!.registradoEm) : null,
          });
        });
    busca.catch((f) => vigente && setErro(mensagemDe(f)));
    return () => {
      vigente = false;
    };
  }, [a, versao]);

  const total = parcelas && somar(parcelas.map((p) => p.valor));
  const pago = parcelas && somar(parcelas.map((p) => p.pago));
  const linhas: [string, string | null][] = [
    ["Tipo", a.tipo === "receber" ? "Tenho a receber" : "Tenho a pagar"],
    ["Descrição", a.descricao],
    ["Categoria", categoria(a.categoria).nome],
    ["Chave PIX", a.chavePix],
    ...(a.parcelamentoId
      ? ([
          ["Frequência", FREQUENCIAS.find((f) => f.valor === (a.frequencia ?? "mensal"))!.nome + (a.intervaloDias ? ` (a cada ${a.intervaloDias} dias)` : "")],
          ["Total", total && moeda(total)],
          ["Quitadas", parcelas && `${parcelas.filter((p) => p.baixadoEm).length}/${parcelas.length} parcelas`],
          [jaPago(a), pago && moeda(pago)],
          ["Falta", total && pago && moeda(String((Math.round(Number(total) * 100) - Math.round(Number(pago) * 100)) / 100))],
        ] as [string, string | null][])
      : ([
          ["Valor", moeda(atual.valor)],
          [jaPago(a), moeda(atual.pago)],
          ["Falta", moeda(atual.restante)],
          ["Data", dia(atual.data)],
          ["Situação", atual.baixadoEm ? "Baixado" : Number(atual.pago) > 0 ? "Parcialmente pago" : "Em aberto"],
          ["Baixa em", atual.baixadoEm ? registro(atual.baixadoEm) : null],
          ["Cadastrado em", registro(atual.criadoEm)],
          ["Atualizado em", atual.atualizadoEm !== atual.criadoEm ? registro(atual.atualizadoEm) : null],
        ] as [string, string | null][])),
  ];

  return (
    <>
      <dl className="dados-acerto">
        {linhas
          .filter(([, v]) => v)
          .map(([rotulo, v]) => (
            <div key={rotulo} style={{ display: "contents" }}>
              <dt>{rotulo}</dt>
              <dd>{v}</dd>
            </div>
          ))}
      </dl>
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      {a.parcelamentoId ? (
        <>
          <h3>Parcelas</h3>
          {!parcelas && !erro && <p className="apoio">Carregando…</p>}
          <ul className="parcelas">
            {parcelas?.map((p) => (
              <li key={p.id}>
                <div className="parcela-topo">
                  <strong>
                    {p.parcela}/{p.parcelas} · {moeda(p.valor)}
                  </strong>
                  <span className={`selo-acerto ${p.baixadoEm ? "baixado" : p.tipo}`}>{situacao(p)}</span>
                </div>
                <p className="apoio">
                  Vencimento {dia(p.data)}
                  {p.baixadoEm && ` · Baixa em ${registro(p.baixadoEm)}`}
                  {!p.baixadoEm && Number(p.pago) > 0 && ` · ${jaPago(p)} ${moeda(p.pago)}, falta ${moeda(p.restante)}`}
                </p>
                <Acoes acerto={p} abrir={abrir} />
                <Movimentos acerto={p} versao={versao} abrir={abrir} />
              </li>
            ))}
          </ul>
        </>
      ) : (
        <>
          <Acoes acerto={atual} abrir={abrir} />
          <Movimentos acerto={atual} versao={versao} abrir={abrir} aberto />
        </>
      )}
    </>
  );
}

function Acoes({ acerto: a, abrir }: { acerto: Acerto; abrir: (janela: Janela) => void }) {
  return (
    <div className="acoes">
      {!a.baixadoEm && (
        <>
          <button type="button" className="secundario" onClick={() => abrir({ tipo: "parcial", acerto: a })}>
            <Icone nome="cash-coin" /> Registrar pagamento parcial
          </button>
          <button type="button" className="secundario" onClick={() => abrir({ tipo: "baixar", acerto: a })}>
            <Icone nome="check2-circle" /> Dar baixa
          </button>
          <button type="button" className="secundario" onClick={() => abrir({ tipo: "editar", acerto: a })}>
            <Icone nome="pencil" /> Editar
          </button>
        </>
      )}
      <button type="button" className="secundario" onClick={() => abrir({ tipo: "excluir", acerto: a })}>
        <Icone nome="trash" /> Excluir
      </button>
    </div>
  );
}

/** Histórico de pagamentos: nada é apagado, o cancelado fica marcado. Nas parcelas, só abre a pedido. */
function Movimentos({ acerto, versao, abrir, aberto = false }: { acerto: Acerto; versao: number; abrir: (janela: Janela) => void; aberto?: boolean }) {
  const [mostrar, setMostrar] = useState(aberto);
  const [itens, setItens] = useState<PagamentoDeAcerto[] | null>(null);
  const [erro, setErro] = useState<string | null>(null);

  useEffect(() => {
    if (!mostrar) return;
    let vigente = true;
    listarPagamentosDoAcerto(acerto.id)
      .then((d) => vigente && setItens(d))
      .catch((f) => vigente && setErro(mensagemDe(f)));
    return () => {
      vigente = false;
    };
  }, [mostrar, acerto.id, versao]);

  if (!mostrar) {
    return (
      <button type="button" className="secundario" onClick={() => setMostrar(true)}>
        Ver histórico de pagamentos
      </button>
    );
  }

  return (
    <>
      <p className="apoio">Histórico de pagamentos</p>
      {erro && <p className="erro">{erro}</p>}
      {itens?.length === 0 && <p className="apoio">{acerto.baixadoEm ? "Baixa anterior ao histórico de pagamentos." : "Nenhum pagamento registrado."}</p>}
      <ul className="movimentos">
        {itens?.map((m) => (
          <li key={m.id} className={m.canceladoEm ? "cancelado" : undefined}>
            <div className="parcela-topo">
              <strong>{moeda(m.valor)}</strong>
              <span>{dia(m.data)}</span>
            </div>
            {m.observacao && <p className="apoio">{m.observacao}</p>}
            <p className="apoio">
              Registrado por você em {registro(m.registradoEm)}
              {m.canceladoEm && ` · Cancelado em ${registro(m.canceladoEm)}`}
            </p>
            {!m.canceladoEm && (
              <button type="button" className="secundario" onClick={() => abrir({ tipo: "cancelar", acerto, pagamento: m })}>
                Cancelar pagamento
              </button>
            )}
          </li>
        ))}
      </ul>
    </>
  );
}

/** Um recebimento (ou pagamento) de parte do valor. Cada um vira um registro próprio. */
function PagamentoParcial({ acerto: a, aoSalvar, aoCancelar }: { acerto: Acerto; aoSalvar: () => void; aoCancelar: () => void }) {
  const [valor, setValor] = useState("");
  const [data, setData] = useState(hoje);
  const [observacao, setObservacao] = useState("");
  const [erro, setErro] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);
  const chave = useRef<string>(crypto.randomUUID());

  async function enviar(e: React.FormEvent) {
    e.preventDefault();
    setErro(null);
    const quantia = valorEmReais(valor);
    if (!quantia) {
      setErro("Informe um valor positivo em reais, como 1.200,50.");
      return;
    }
    if (Number(quantia) > Number(a.restante)) {
      setErro(`O valor não pode passar do que falta: ${moeda(a.restante)}.`);
      return;
    }
    setOcupado(true);
    try {
      await registrarPagamentoDoAcerto(a.id, { valor: quantia, data, observacao }, chave.current);
      aoSalvar();
    } catch (f) {
      setErro(mensagemDe(f));
      setOcupado(false);
    }
  }

  return (
    <form noValidate onSubmit={enviar}>
      <p className="apoio">
        {a.nome} · {a.descricao}
        {a.parcela ? ` · parcela ${a.parcela}/${a.parcelas}` : ""}. Falta {moeda(a.restante)}.
      </p>
      <label htmlFor="p-valor">Valor pago (R$)</label>
      <input id="p-valor" inputMode="decimal" autoComplete="off" placeholder="0,00" value={valor} onChange={(e) => setValor(e.target.value)} />
      <Calendario rotulo="Data do pagamento" valor={data} aoMudar={setData} />
      <label htmlFor="p-observacao">Observação (opcional)</label>
      <input id="p-observacao" maxLength={200} autoComplete="off" value={observacao} onChange={(e) => setObservacao(e.target.value)} />
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      <button className="principal" disabled={ocupado || !valor.trim()}>
        {ocupado ? "Salvando…" : "Registrar pagamento"}
      </button>
      <button type="button" className="secundario" onClick={aoCancelar}>
        Cancelar
      </button>
    </form>
  );
}

function Confirmacao({ texto, rotulo, perigo, acao, aoCancelar }: { texto: string; rotulo: string; perigo: boolean; acao: () => Promise<void>; aoCancelar: () => void }) {
  const [erro, setErro] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);
  return (
    <>
      <p>{texto}</p>
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      <button
        type="button"
        className={perigo ? "perigo" : "principal"}
        disabled={ocupado}
        onClick={() => {
          setErro(null);
          setOcupado(true);
          acao().catch((f) => {
            setErro(mensagemDe(f));
            setOcupado(false);
          });
        }}
      >
        {rotulo}
      </button>
      <button type="button" className="secundario" onClick={aoCancelar}>
        Voltar
      </button>
    </>
  );
}

/** Excluir uma parcela ou o que resta do parcelamento. As baixadas nunca saem em conjunto. */
function ExcluirParcela({ acerto: a, aoConcluir, aoCancelar }: { acerto: Acerto; aoConcluir: (mensagem: string) => void; aoCancelar: () => void }) {
  const [parcelas, setParcelas] = useState<Acerto[] | null>(null);
  const [tudo, setTudo] = useState(false);
  const [erro, setErro] = useState<string | null>(null);

  useEffect(() => {
    listarParcelas(a.parcelamentoId!)
      .then(setParcelas)
      .catch((f) => setErro(mensagemDe(f)));
  }, [a.parcelamentoId]);

  const abertas = parcelas?.filter((p) => !p.baixadoEm) ?? [];
  const baixadas = (parcelas?.length ?? 0) - abertas.length;

  return (
    <>
      {erro && <p className="erro">{erro}</p>}
      {abertas.length > 0 && (
        <fieldset>
          <legend>O que excluir?</legend>
          <label className="opcao">
            <input type="radio" name="alcance-da-exclusao" checked={!tudo} onChange={() => setTudo(false)} /> Só a parcela {a.parcela}/{a.parcelas}
          </label>
          <label className="opcao">
            <input type="radio" name="alcance-da-exclusao" checked={tudo} onChange={() => setTudo(true)} /> Todas as parcelas em aberto
          </label>
        </fieldset>
      )}
      <Confirmacao
        key={String(tudo)}
        texto={
          tudo
            ? `Serão excluídas ${abertas.length} parcela(s) em aberto, somando ${moeda(somar(abertas.map((p) => p.valor)))}. ${baixadas} parcela(s) baixada(s) continuam no histórico.${abertas.some((p) => Number(p.pago) > 0) ? ` Atenção: há ${moeda(somar(abertas.map((p) => p.pago)))} já pagos em parcelas que serão excluídas.` : ""}`
            : `Excluir a parcela ${a.parcela}/${a.parcelas} (${moeda(a.valor)}, vencimento ${dia(a.data)})? As outras parcelas não mudam.${Number(a.pago) > 0 && !a.baixadoEm ? ` Atenção: ela já tem ${moeda(a.pago)} pagos.` : ""}`
        }
        rotulo="Confirmar exclusão"
        perigo
        acao={async () => {
          if (tudo) await excluirParcelamento(a.parcelamentoId!);
          else await excluirAcerto(a.id);
          aoConcluir(tudo ? "Parcelas em aberto excluídas." : "Parcela excluída.");
        }}
        aoCancelar={aoCancelar}
      />
    </>
  );
}

function Formulario({ acerto, aoSalvar, aoCancelar }: { acerto: Acerto | null; aoSalvar: () => void; aoCancelar: () => void }) {
  const [form, setForm] = useState<Omit<PedidoDeAcerto, "tipo"> & { tipo: PedidoDeAcerto["tipo"] | "" }>({
    tipo: acerto?.tipo ?? "",
    nome: acerto?.nome ?? "",
    descricao: acerto?.descricao ?? "",
    data: acerto?.data ?? hoje(),
    categoria: acerto?.categoria ?? "",
    valor: acerto?.valor.replace(".", ",") ?? "",
    chavePix: acerto?.chavePix ?? "",
  });
  const [erro, setErro] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);
  const chave = useRef<string>(crypto.randomUUID());
  const [frequencia, setFrequencia] = useState<FrequenciaDeAcerto>("avista");
  const [quantidade, setQuantidade] = useState("");
  const [intervalo, setIntervalo] = useState("");
  const parcelado = frequencia !== "avista";
  /** Presente quando se edita o parcelamento inteiro. */
  const [conjunto, setConjunto] = useState<Acerto[] | null>(null);
  const [ciente, setCiente] = useState(false);
  const parcelas = Number(quantidade);

  async function escolherAlcance(inteiro: boolean) {
    setErro(null);
    setCiente(false);
    if (!inteiro) {
      setConjunto(null);
      setForm((f) => ({ ...f, valor: acerto!.valor.replace(".", ","), data: acerto!.data }));
      return;
    }
    try {
      const todas = await listarParcelas(acerto!.parcelamentoId!);
      setConjunto(todas);
      setForm((f) => ({ ...f, valor: somar(todas.map((p) => p.valor)).replace(".", ","), data: todas.find((p) => !p.baixadoEm)?.data ?? f.data }));
    } catch (falha) {
      setErro(mensagemDe(falha));
    }
  }

  async function enviar(e: React.FormEvent) {
    e.preventDefault();
    if (!form.tipo) return;
    setErro(null);
    const valor = valorEmReais(form.valor);
    if (!valor) {
      setErro("Informe um valor positivo em reais, como 1.200,50.");
      return;
    }
    if (parcelado && !(Number.isInteger(parcelas) && parcelas >= 2 && parcelas <= 120)) {
      setErro("Informe de 2 a 120 parcelas.");
      return;
    }
    const dias = Number(intervalo);
    if (frequencia === "personalizado" && !(dias >= 1 && dias <= 365)) {
      setErro("Informe um intervalo de 1 a 365 dias.");
      return;
    }
    setOcupado(true);
    const pedido: PedidoDeAcerto = { ...form, tipo: form.tipo, valor, ...(parcelado ? { parcelas, frequencia } : {}), ...(frequencia === "personalizado" ? { intervaloDias: dias } : {}) };
    try {
      if (conjunto) await editarParcelamento(acerto!.parcelamentoId!, pedido);
      else if (acerto) await editarAcerto(acerto.id, pedido);
      else await criarAcerto(pedido, chave.current);
      aoSalvar();
    } catch (f) {
      setErro(mensagemDe(f));
      setOcupado(false);
    }
  }

  return (
    <form noValidate onSubmit={enviar}>
      {!acerto && (
        <>
          <label htmlFor="a-frequencia">Forma de pagamento</label>
          <select id="a-frequencia" value={frequencia} onChange={(e) => setFrequencia(e.target.value as FrequenciaDeAcerto)}>
            {FREQUENCIAS.map((f) => (
              <option key={f.valor} value={f.valor}>
                {f.nome}
              </option>
            ))}
          </select>
        </>
      )}
      {acerto?.parcelamentoId && (
        <fieldset>
          <legend>O que editar?</legend>
          {[false, true].map((inteiro) => (
            <label key={String(inteiro)} className="opcao">
              <input type="radio" name="alcance-da-edicao" checked={(conjunto !== null) === inteiro} onChange={() => void escolherAlcance(inteiro)} />
              {inteiro ? "O parcelamento inteiro" : `Só a parcela ${acerto.parcela}/${acerto.parcelas}`}
            </label>
          ))}
        </fieldset>
      )}
      <fieldset>
        <legend>Tipo</legend>
        {(["receber", "pagar"] as const).map((t) => (
          <label key={t} className="opcao">
            <input type="radio" name="tipo-do-acerto" checked={form.tipo === t} onChange={() => setForm({ ...form, tipo: t })} />
            {t === "receber" ? "Tenho a receber" : "Tenho a pagar"}
          </label>
        ))}
      </fieldset>
      <label htmlFor="a-nome">Nome da pessoa</label>
      <input id="a-nome" maxLength={80} autoComplete="off" value={form.nome} onChange={(e) => setForm({ ...form, nome: e.target.value })} />
      <label htmlFor="a-descricao">Descrição</label>
      <input id="a-descricao" maxLength={200} placeholder="Ex.: empréstimo" value={form.descricao} onChange={(e) => setForm({ ...form, descricao: e.target.value })} />
      <label htmlFor="a-valor">{parcelado || conjunto ? "Valor total (R$)" : "Valor (R$)"}</label>
      <input id="a-valor" inputMode="decimal" autoComplete="off" placeholder="0,00" value={form.valor} onChange={(e) => setForm({ ...form, valor: e.target.value })} />
      {parcelado && (
        <>
          <label htmlFor="a-parcelas">Quantidade de parcelas</label>
          <input id="a-parcelas" inputMode="numeric" autoComplete="off" value={quantidade} onChange={(e) => setQuantidade(e.target.value.replace(/\D/g, "").slice(0, 3))} />
          {frequencia === "personalizado" && (
            <>
              <label htmlFor="a-intervalo">De quantos em quantos dias</label>
              <input id="a-intervalo" inputMode="numeric" autoComplete="off" value={intervalo} onChange={(e) => setIntervalo(e.target.value.replace(/\D/g, "").slice(0, 3))} />
            </>
          )}
          {parcelas > 1 && valorEmReais(form.valor) && (
            <p className="apoio" role="status">
              {parcelas} parcelas {frequencia === "personalizado" ? (intervalo ? `a cada ${intervalo} dia(s),` : "") : FREQUENCIAS.find((f) => f.valor === frequencia)!.entre} de cerca de {moeda(String(Number(valorEmReais(form.valor)) / parcelas))}. A soma é exatamente o valor total.
            </p>
          )}
        </>
      )}
      <Calendario rotulo={parcelado ? "Data da primeira parcela" : conjunto ? "Vencimento da próxima parcela em aberto" : "Data"} permiteFuturo={parcelado || Boolean(acerto?.parcelamentoId)} valor={form.data} aoMudar={(data) => setForm({ ...form, data })} />
      <SeletorDeCategoria valor={form.categoria} aoMudar={(c) => setForm({ ...form, categoria: c })} />
      <label htmlFor="a-pix">Chave PIX da pessoa (opcional)</label>
      <input id="a-pix" maxLength={140} autoComplete="off" autoCapitalize="off" spellCheck={false} value={form.chavePix} onChange={(e) => setForm({ ...form, chavePix: e.target.value })} />
      {conjunto && (
        <>
          <p className="apoio">
            Mudam {conjunto.filter((p) => !p.baixadoEm).length} parcela(s) em aberto. {conjunto.filter((p) => p.baixadoEm).length} baixada(s) ficam como estão. Se o
            total mudar, o que falta é redividido; se a data mudar, as próximas são remarcadas no mesmo intervalo.
          </p>
          <label className="confirmacao">
            <input type="checkbox" checked={ciente} onChange={(e) => setCiente(e.target.checked)} /> Confirmo a alteração do parcelamento inteiro
          </label>
        </>
      )}
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      <button className="principal" disabled={ocupado || (conjunto !== null && !ciente) || !form.tipo || !form.nome.trim() || !form.descricao.trim() || !form.valor.trim() || !form.categoria}>
        {ocupado ? "Salvando…" : acerto ? "Salvar" : "Registrar"}
      </button>
      <button type="button" className="secundario" onClick={aoCancelar}>
        Cancelar
      </button>
    </form>
  );
}
