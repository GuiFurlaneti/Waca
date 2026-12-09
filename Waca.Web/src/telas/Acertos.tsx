import { useEffect, useRef, useState } from "react";
import { baixarAcerto, cancelarPagamentoDoAcerto, criarAcerto, desfazerUltimaQuitacao, ultimaQuitacao, type QuitacaoDesfazivel, editarAcerto, editarParcelamento, excluirAcerto, excluirParcelamento, listarAcertos, listarPagamentosDoAcerto, listarParcelas, obterAcerto, quitarParcelamento, registrarEntradaDoParcelamento, registrarPagamentoDoAcerto, type Acerto, type FiltroDeAcertos, type FrequenciaDeAcerto, type PagamentoDeAcerto, type PedidoDeAcerto, type VisaoDosAcertos } from "../api";
import { Cabecalho } from "../componentes/Cabecalho";
import { Calendario } from "../componentes/Calendario";
import { categoria, SeletorDeCategoria } from "../componentes/Categorias";
import { dia, hoje, moeda, registro, valorEmReais } from "../componentes/Formato";
import { Icone, IconeAcertos } from "../componentes/Icone";
import { Modal } from "../componentes/Modal";
import { Ilustracao, PainelDoModo } from "../componentes/Modos";
import { Barra, consumirOrigem, Valor, type Origem } from "../componentes/Movimento";
import { Paginacao } from "../componentes/Paginacao";
import { Revisao } from "../componentes/Revisao";
import { mensagemDe } from "../mensagens";

const ABAS: { valor: FiltroDeAcertos; texto: string }[] = [
  { valor: "todos", texto: "Todos" },
  { valor: "pagar", texto: "A pagar" },
  { valor: "receber", texto: "A receber" },
  { valor: "baixados", texto: "Quitados" },
];

const rotuloDoTipo = (a: Acerto) => (a.tipo === "receber" ? "A receber" : "A pagar");
const somar = (valores: string[]) => String(valores.reduce((s, v) => s + Math.round(Number(v) * 100), 0) / 100);
const progresso = (a: Acerto) => `${a.compromisso!.quitadas}/${a.compromisso!.parcelas} parcelas quitadas`;
const jaPago = (a: Acerto) => (a.tipo === "receber" ? "Recebido" : "Pago");
const situacao = (a: Acerto) => (a.baixadoEm ? "Quitada" : a.data < hoje() ? "Vencida" : Number(a.pago) > 0 ? "Parcialmente paga" : "Pendente");

const FREQUENCIAS: { valor: FrequenciaDeAcerto; nome: string; entre: string }[] = [
  { valor: "avista", nome: "À vista", entre: "" },
  { valor: "mensal", nome: "Mensal", entre: "mensais" },
  { valor: "bimestral", nome: "Bimestral", entre: "bimestrais" },
  { valor: "trimestral", nome: "Trimestral", entre: "trimestrais" },
  { valor: "semestral", nome: "Semestral", entre: "semestrais" },
  { valor: "anual", nome: "Anual", entre: "anuais" },
  { valor: "personalizado", nome: "Personalizado", entre: "" },
];

/** Mesma conta do servidor: centavos inteiros, com a sobra nas primeiras parcelas. */
function dividir(total: string, quantidade: number): string[] {
  const centavos = Math.round(Number(total) * 100);
  const cada = Math.floor(centavos / quantidade);
  const sobra = centavos % quantidade;
  return Array.from({ length: quantidade }, (_, i) => ((cada + (i < sobra ? 1 : 0)) / 100).toFixed(2));
}

/** Data da parcela `passos`, como o servidor: meses somados a partir da primeira, presos ao último dia do mês. */
function vencimentoDaParcela(primeira: string, passos: number, frequencia: FrequenciaDeAcerto, dias: number): string {
  const [a, m, d] = primeira.split("-").map(Number) as [number, number, number];
  const meses = { bimestral: 2, trimestral: 3, semestral: 6, anual: 12 }[frequencia as string] ?? 1;
  const data =
    frequencia === "personalizado"
      ? new Date(Date.UTC(a, m - 1, d + dias * passos))
      : new Date(Date.UTC(a, m - 1 + meses * passos, Math.min(d, new Date(Date.UTC(a, m + meses * passos, 0)).getUTCDate())));
  return data.toISOString().slice(0, 10);
}

type Janela =
  | { tipo: "novo" }
  /** `inteiro`: a ação vale para o parcelamento todo, não só para a parcela. */
  | { tipo: "editar" | "detalhes" | "baixar" | "parcial" | "excluir" | "quitar"; acerto: Acerto; inteiro?: boolean }
  | { tipo: "cancelar"; acerto: Acerto; pagamento: PagamentoDeAcerto }
  /** `acerto` é a parcela aberta ou o item da lista; `conjunto`, quando a quitação é a do contrato inteiro. */
  | { tipo: "desfazer"; acerto: Acerto; quitacao: QuitacaoDesfazivel; conjunto: boolean };

const percentual = (pago: string, total: string) => (Number(total) > 0 ? Math.min(100, Math.floor((Number(pago) / Number(total)) * 100)) : 0);

/** Cartão da referência: restante em destaque, progresso, situação e ações no "⋯". */
function CartaoDoCompromisso({ acerto: a, aoVer, aoAbrir }: { acerto: Acerto; aoVer: () => void; aoAbrir: (janela: Janela) => void }) {
  const total = a.compromisso?.total ?? a.valor;
  const pago = a.compromisso?.pago ?? a.pago;
  const restante = a.compromisso?.restante ?? a.restante;
  const quitado = a.compromisso ? a.compromisso.quitadas === a.compromisso.parcelas : Boolean(a.baixadoEm);
  const vencido = !quitado && !a.baixadoEm && a.data < hoje();
  const parte = quitado ? 100 : percentual(pago, total);
  const acoes: [string, () => void][] = [
    [a.compromisso ? "Ver parcelas" : "Ver detalhes", aoVer],
    ...(a.compromisso && !quitado
      ? ([
          ["Adicionar entrada", () => aoAbrir({ tipo: "parcial", acerto: a, inteiro: true })],
          ["Quitar contrato", () => aoAbrir({ tipo: "quitar", acerto: a })],
          ["Editar", () => aoAbrir({ tipo: "editar", acerto: a, inteiro: true })],
          ["Excluir", () => aoAbrir({ tipo: "excluir", acerto: a, inteiro: true })],
        ] as [string, () => void][])
      : []),
    ...(!a.compromisso && !a.baixadoEm
      ? ([
          ["Adicionar entrada", () => aoAbrir({ tipo: "parcial", acerto: a })],
          ["Dar baixa", () => aoAbrir({ tipo: "baixar", acerto: a })],
          ["Editar", () => aoAbrir({ tipo: "editar", acerto: a })],
          ["Excluir", () => aoAbrir({ tipo: "excluir", acerto: a })],
        ] as [string, () => void][])
      : []),
  ];

  return (
    <li className="compromisso">
      <div className="compromisso-topo">
        <div className="compromisso-abrir">
          <strong>{a.descricao}</strong>
          <span>
            {a.nome} · {categoria(a.categoria).nome}
          </span>
        </div>
        <details className="menu-acoes" onKeyDown={(e) => e.key === "Escape" && (e.currentTarget.open = false)}>
          <summary aria-label={`Ações de ${a.descricao}`}>
            <Icone nome="three-dots" />
          </summary>
          <div>
            {acoes.map(([rotulo, acao]) => (
              <button
                key={rotulo}
                type="button"
                onClick={(e) => {
                  e.currentTarget.closest("details")!.open = false;
                  acao();
                }}
              >
                {rotulo}
              </button>
            ))}
          </div>
        </details>
      </div>
      <span className="compromisso-rotulo">Valor restante</span>
      <p className="compromisso-restante">
        <strong>{moeda(restante)}</strong>
        <span className={`selo-acerto ${a.tipo}`}>{rotuloDoTipo(a)}</span>
      </p>
      <span className="compromisso-rotulo">Valor original {moeda(total)}</span>
      <Barra chave={`cartao-${a.parcelamentoId ?? a.id}`} valor={parte} rotulo={`${parte}% quitado`} />
      <p className="compromisso-situacao">
        <span>{a.compromisso ? progresso(a).replace("/", " de ") : quitado ? "Pagamento à vista quitado" : `${jaPago(a)} ${moeda(pago)}`}</span>
        {quitado ? <span className="selo-situacao quitado">Quitado</span> : vencido ? <span className="selo-situacao vencido">Vencido</span> : null}
      </p>
      {/* No parcelamento em aberto, o cartão é representado pela próxima parcela. */}
      <p className="compromisso-vencimento">
        {quitado && a.baixadoEm ? (
          `Quitado em ${registro(a.baixadoEm)}`
        ) : a.compromisso && !quitado ? (
          <>
            Próxima parcela <strong>{moeda(a.restante)}</strong> · {vencido ? "venceu" : "vence"} {dia(a.data)}
          </>
        ) : (
          `${vencido ? "Venceu" : "Vence"} ${dia(a.data)}`
        )}
      </p>
      <button type="button" className="secundario compromisso-ver" aria-label={`${a.compromisso ? "Ver parcelas" : "Ver detalhes"} de ${a.descricao}`} onClick={aoVer}>
        {a.compromisso ? "Ver parcelas" : "Ver detalhes"} <Icone nome="chevron-right" />
      </button>
    </li>
  );
}

/** Pendências individuais da própria pessoa, sem relação com Waquinhas ou Rats. Os totais vêm do servidor. */
export function Acertos({ abrir }: { abrir?: string }) {
  const [filtro, setFiltro] = useState<{ aba: FiltroDeAcertos; busca: string; pagina: number; tamanho: number }>({ aba: "todos", busca: "", pagina: 1, tamanho: 10 });
  const [explicando, setExplicando] = useState(false);
  const [dados, setDados] = useState<VisaoDosAcertos | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [janela, setJanela] = useState<Janela | null>(null);
  const [versao, setVersao] = useState(0);
  // Parcela aberta a partir de outra tela: fica destacada, e fechar volta ao Início quando veio de lá.
  const [veioDe, setVeioDe] = useState<{ origem: Origem | null; parcela: string } | null>(null);
  // Compromisso em que a pessoa acabou de registrar um valor: só ele comemora a quitação.
  const [acabouDeRegistrar, setAcabouDeRegistrar] = useState<string | null>(null);

  // Veio da lista de grupos ou do Início: abre o formulário de um acerto novo ou os detalhes deste acerto.
  useEffect(() => {
    if (!abrir) return;
    if (abrir === "novo") {
      setJanela({ tipo: "novo" });
      // Recarregar a página não deve reabrir o formulário.
      window.history.replaceState(null, "", "#/acertos");
      return;
    }
    let atual = true;
    obterAcerto(abrir)
      .then((acerto) => {
        if (!atual) return;
        setVeioDe({ origem: consumirOrigem(), parcela: acerto.id });
        setJanela({ tipo: "detalhes", acerto });
      })
      .catch((f) => atual && setAviso(mensagemDe(f)));
    return () => {
      atual = false;
    };
  }, [abrir]);

  useEffect(() => {
    let atual = true;
    listarAcertos(filtro.aba, filtro.pagina, filtro.tamanho, filtro.busca)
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

  /** Baixa ou pagamento parcial: se o compromisso ficou quitado, os detalhes mostram a comemoração. */
  async function registrado(acerto: Acerto, mensagem: string) {
    setAcabouDeRegistrar(acerto.parcelamentoId ?? acerto.id);
    const deFora = origem === null;
    concluir(mensagem);
    if (!deFora) return;
    try {
      const quitou = acerto.parcelamentoId ? (await listarParcelas(acerto.parcelamentoId)).every((p) => p.baixadoEm) : Boolean((await obterAcerto(acerto.id)).baixadoEm);
      if (quitou) setJanela({ tipo: "detalhes", acerto });
    } catch {
      // A gravação já deu certo; sem a conferência, só não há comemoração.
    }
  }

  function concluir(mensagem: string) {
    fechar();
    setAviso(mensagem);
    setVersao((v) => v + 1);
  }

  /** Depois de editar ou excluir, o que os detalhes mostravam deixa de valer: volta para a lista. */
  function encerrar(mensagem: string) {
    setOrigem(null);
    setVeioDe(null);
    setJanela(null);
    setAviso(mensagem);
    setVersao((v) => v + 1);
  }

  function verDetalhes(acerto: Acerto) {
    setAviso(null);
    setVeioDe(null);
    setJanela({ tipo: "detalhes", acerto });
  }

  return (
    <main className="pagina">
      <Cabecalho />
      <div className="acertos-topo">
        <h1 className="titulo-acertos">
          <IconeAcertos /> Acertos
        </h1>
        <button type="button" className="principal novo-acerto" onClick={() => setJanela({ tipo: "novo" })}>
          <Icone nome="plus-lg" /> Novo acerto
        </button>
      </div>
      <p className="apoio">Saiba quanto você tem a pagar ou a receber, e quando. Só você vê estes registros.</p>
      <button type="button" className="discreto como-funciona" aria-haspopup="dialog" onClick={() => setExplicando(true)}>
        <Icone nome="info-circle" /> Como funciona?
      </button>
      {explicando && (
        <PainelDoModo
          modo="acertos"
          aoFechar={() => setExplicando(false)}
          aoAgir={() => {
            setExplicando(false);
            setJanela({ tipo: "novo" });
          }}
        />
      )}

      {dados && (
        <>
          <div className="totais-acertos">
            <div className="pagar">
              <span>
                <Icone nome="arrow-up-right" /> Tenho a pagar
              </span>
              <strong>{moeda(dados.aPagar)}</strong>
            </div>
            <div className="receber">
              <span>
                <Icone nome="arrow-down-right" /> Tenho a receber
              </span>
              <strong>{moeda(dados.aReceber)}</strong>
            </div>
          </div>
          <details className="opcionais diferenca">
            <summary>Diferença em aberto</summary>
            <p className="diferenca-aberta">
              <span>{Number(dados.liquido) < 0 ? "Saldo devedor" : "Saldo"}</span>
              <strong>{moeda(dados.liquido)}</strong>
              <small>É o valor a receber menos o valor a pagar. O resumo não compensa os acertos.</small>
            </p>
          </details>
        </>
      )}

      {aviso && (
        <p className="dica" role="status">
          {aviso}
        </p>
      )}

      <h2>Compromissos</h2>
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
      <label htmlFor="buscar-compromisso">Buscar compromisso</label>
      <div className="filtros busca-e-pagina">
        <input
          id="buscar-compromisso"
          type="search"
          placeholder="Pessoa ou assunto"
          maxLength={80}
          value={filtro.busca}
          onChange={(e) => setFiltro({ ...filtro, busca: e.target.value, pagina: 1 })}
        />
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
      {filtro.aba === "baixados" && <p className="apoio">Histórico: da quitação mais recente para a mais antiga.</p>}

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
        filtro.busca.trim() || filtro.aba !== "todos" ? (
          <div className="vazio-busca">
            <strong>Nenhum acerto encontrado</strong>
            <p>{filtro.busca.trim() ? "Tente outro nome, outra descrição ou mude o filtro." : "Mude o filtro para ver outros acertos."}</p>
            <button
              type="button"
              className="secundario"
              onClick={() => {
                setDados(null);
                setFiltro({ ...filtro, busca: "", aba: "todos", pagina: 1 });
              }}
            >
              Limpar busca e filtros
            </button>
          </div>
        ) : (
          <div className="vazio-ilustrado">
            <Ilustracao nome="EMPTY-02-sem-acertos" largura={640} altura={364} />
            <strong>Nenhum acerto por aqui ainda.</strong>
            <p>Use Novo acerto para organizar o que você tem a pagar e a receber.</p>
            <div>
              <button type="button" className="principal pequeno" onClick={() => setJanela({ tipo: "novo" })}>
                Novo acerto
              </button>
            </div>
          </div>
        )
      ) : (
        <ul className="compromissos">
          {dados.itens.map((a) => (
            <CartaoDoCompromisso key={a.parcelamentoId ?? a.id} acerto={a} aoVer={() => verDetalhes(a)} aoAbrir={setJanela} />
          ))}
        </ul>
      )}
      {dados && <Paginacao pagina={dados.pagina} total={dados.total} totalDePaginas={dados.totalDePaginas} aoMudar={(pagina) => setFiltro({ ...filtro, pagina })} />}

      {(janela?.tipo === "novo" || janela?.tipo === "editar") && (
        <Modal titulo={janela.tipo === "novo" ? "Novo acerto" : "Editar acerto"} aoFechar={fechar}>
          <Formulario
            acerto={janela.tipo === "editar" ? janela.acerto : null}
            inteiro={janela.tipo === "editar" && janela.inteiro}
            aoCancelar={fechar}
            aoSalvar={() => encerrar(janela.tipo === "novo" ? "Acerto registrado." : "Acerto atualizado.")}
          />
        </Modal>
      )}
      {janela?.tipo === "detalhes" && (
        <Modal
          titulo="Detalhes do acerto"
          aoFechar={() => {
            setJanela(null);
            setAcabouDeRegistrar(null);
            const voltar = veioDe?.origem === "Início";
            setVeioDe(null);
            if (voltar) window.history.back();
            // Fechado, recarregar a página não deve reabrir o mesmo acerto.
            else if (abrir) window.history.replaceState(null, "", "#/acertos");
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
            destaque={veioDe?.origem ? veioDe : null}
            celebrar={acabouDeRegistrar === (janela.acerto.parcelamentoId ?? janela.acerto.id)}
            abrir={(proxima) => {
              setOrigem(janela.acerto);
              setJanela(proxima);
            }}
          />
        </Modal>
      )}
      {janela?.tipo === "excluir" && janela.acerto.parcelamentoId && (
        <Modal titulo={janela.inteiro ? "Excluir compromisso" : "Excluir parcela"} aoFechar={fechar}>
          <ExcluirParcela
            acerto={janela.acerto}
            inteiro={janela.inteiro}
            aoConcluir={encerrar}
            aoCancelar={fechar}
          />
        </Modal>
      )}
      {janela?.tipo === "parcial" && (
        <Modal titulo={janela.inteiro || !janela.acerto.parcelamentoId ? "Adicionar entrada" : "Registrar pagamento parcial"} aoFechar={fechar}>
          <PagamentoParcial acerto={janela.acerto} inteiro={janela.inteiro} aoSalvar={() => void registrado(janela.acerto, "Entrada registrada.")} aoCancelar={fechar} />
        </Modal>
      )}
      {janela?.tipo === "quitar" && (
        <Modal titulo="Quitar contrato" aoFechar={fechar}>
          <QuitarContrato acerto={janela.acerto} aoSalvar={() => void registrado(janela.acerto, "Contrato quitado.")} aoCancelar={fechar} />
        </Modal>
      )}
      {janela?.tipo === "desfazer" && (
        <Modal titulo="Desfazer última quitação" aoFechar={fechar}>
          <Confirmacao
            texto={`Desfazer a última quitação de "${janela.acerto.descricao}" (${janela.acerto.nome})? O acerto será reaberto e voltará para os pendentes, com ${moeda(janela.quitacao.valor ?? "0")} em aberto novamente. Os registros anteriores continuam no histórico, marcados como cancelados.`}
            rotulo="Confirmar e reabrir"
            perigo
            acao={async () => {
              await desfazerUltimaQuitacao(janela.conjunto ? janela.acerto.parcelamentoId! : janela.acerto.id, janela.quitacao.operacao!, janela.conjunto);
              encerrar("Quitação desfeita. O acerto voltou para os pendentes.");
            }}
            aoCancelar={fechar}
          />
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
              if (janela.tipo === "baixar") await registrado(janela.acerto, "Baixa registrada.");
              else encerrar("Acerto excluído.");
            }}
            aoCancelar={fechar}
          />
        </Modal>
      )}
    </main>
  );
}

/** Referência estável: o foco vai à parcela uma vez, quando ela aparece. */
function focarParcela(linha: HTMLLIElement | null) {
  linha?.focus({ preventScroll: true });
  linha?.scrollIntoView({ block: "center" });
}

/** Um acerto avulso, ou o carnê inteiro com cada parcela e seus movimentos. */
function Detalhes({
  acerto: a,
  versao,
  abrir,
  destaque,
  celebrar,
}: {
  acerto: Acerto;
  versao: number;
  abrir: (janela: Janela) => void;
  destaque: { origem: Origem | null; parcela: string } | null;
  celebrar: boolean;
}) {
  const [parcelas, setParcelas] = useState<Acerto[] | null>(null);
  const [atual, setAtual] = useState(a);
  const [erro, setErro] = useState<string | null>(null);
  const [desfazivel, setDesfazivel] = useState<QuitacaoDesfazivel | null>(null);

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
  const original = a.parcelamentoId ? total : atual.valor;
  const quitadoAte = a.parcelamentoId ? pago : atual.pago;
  const falta = original !== null && quitadoAte !== null ? String((Math.round(Number(original) * 100) - Math.round(Number(quitadoAte) * 100)) / 100) : null;
  const quitado = a.parcelamentoId ? Boolean(parcelas?.every((p) => p.baixadoEm)) : Boolean(atual.baixadoEm);

  // Só quem está quitado pergunta; a API diz se existe uma operação de quitação que ainda possa ser desfeita.
  useEffect(() => {
    let vigente = true;
    setDesfazivel(null);
    if (quitado) {
      ultimaQuitacao(a.parcelamentoId ?? a.id, Boolean(a.parcelamentoId))
        .then((q) => vigente && setDesfazivel(q.disponivel ? q : null))
        .catch(() => undefined);
    }
    return () => {
      vigente = false;
    };
  }, [quitado, a.id, a.parcelamentoId, versao]);
  const vencido = !quitado && (a.parcelamentoId ? Boolean(parcelas?.some((p) => !p.baixadoEm && p.data < hoje())) : !atual.baixadoEm && atual.data < hoje());
  const parte = quitado ? 100 : original !== null && quitadoAte !== null ? percentual(quitadoAte, original) : 0;
  const linhas: [string, string | null][] = [
    ["Chave PIX", a.chavePix],
    ...(a.parcelamentoId
      ? ([["Frequência", FREQUENCIAS.find((f) => f.valor === (a.frequencia ?? "mensal"))!.nome + (a.intervaloDias ? ` (a cada ${a.intervaloDias} dias)` : "")]] as [string, string | null][])
      : ([
          ["Vencimento", dia(atual.data)],
          ["Quitado em", atual.baixadoEm ? registro(atual.baixadoEm) : null],
          ["Cadastrado em", registro(atual.criadoEm)],
          ["Atualizado em", atual.atualizadoEm !== atual.criadoEm ? registro(atual.atualizadoEm) : null],
        ] as [string, string | null][])),
  ];

  return (
    <>
      <div className="detalhe-cabeca">
        <h3>{a.descricao}</h3>
        <p>
          {a.nome} · {categoria(a.categoria).nome} · {rotuloDoTipo(a)}
        </p>
        {quitado ? <span className="selo-situacao quitado">Quitado</span> : vencido ? <span className="selo-situacao vencido">Vencido</span> : null}
      </div>
      {original !== null && falta !== null && (
        <>
          <div className={quitado || a.tipo === "receber" ? "detalhe-progresso receber" : "detalhe-progresso pagar"}>
            <span>Valor restante</span>
            <strong>
              <Valor chave={`restante-${a.parcelamentoId ?? a.id}`} texto={moeda(falta)} />
            </strong>
            <Barra chave={`detalhe-${a.parcelamentoId ?? a.id}`} valor={parte} rotulo={`${parte}% quitado`} />
            <p>
              <span>
                {parcelas ? `${parcelas.filter((p) => p.baixadoEm).length} de ${parcelas.length} parcelas quitadas` : quitado ? "Pagamento à vista quitado" : "Pagamento à vista"}
              </span>
              <b>{parte}% quitado</b>
            </p>
          </div>
          <div className="detalhe-totais">
            <p>
              <span>Valor original</span>
              <strong>{moeda(original)}</strong>
            </p>
            <p>
              <span>Total {jaPago(a).toLowerCase()}</span>
              <strong>{moeda(quitadoAte!)}</strong>
            </p>
          </div>
        </>
      )}
      {quitado && (
        <div className={celebrar ? "comemoracao nova" : "comemoracao"}>
          <div>
            <strong>Acerto quitado!</strong>
            <p>Todas as parcelas estão registradas no histórico.</p>
            {celebrar && <b>Uma conta a menos!</b>}
          </div>
          <Ilustracao nome="SUCCESS-03-compromisso-quitado" largura={640} altura={640} />
        </div>
      )}
      {quitado && desfazivel && (
        <div className="acoes">
          <button type="button" className="secundario" onClick={() => abrir({ tipo: "desfazer", acerto: a, quitacao: desfazivel, conjunto: Boolean(a.parcelamentoId) })}>
            <Icone nome="arrow-counterclockwise" /> Desfazer última quitação
          </button>
        </div>
      )}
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
          {parcelas && !quitado && (
            <div className="acoes acoes-do-compromisso">
              <button type="button" className="principal" onClick={() => abrir({ tipo: "parcial", acerto: a, inteiro: true })}>
                <Icone nome="cash-coin" /> Adicionar entrada
              </button>
              <button type="button" className="secundario" onClick={() => abrir({ tipo: "quitar", acerto: a })}>
                <Icone nome="check2-circle" /> Quitar contrato
              </button>
              <button type="button" className="secundario" onClick={() => abrir({ tipo: "editar", acerto: a, inteiro: true })}>
                <Icone nome="pencil" /> Editar compromisso
              </button>
              <button type="button" className="secundario" onClick={() => abrir({ tipo: "excluir", acerto: a, inteiro: true })}>
                <Icone nome="trash" /> Excluir compromisso
              </button>
            </div>
          )}
          <h3>Parcelas</h3>
          {!parcelas && !erro && <p className="apoio">Carregando…</p>}
          <ul className="parcelas">
            {parcelas?.map((p) => (
              <li key={p.id} className={destaque?.parcela === p.id ? "parcela-destacada" : undefined} ref={destaque?.parcela === p.id ? focarParcela : undefined} tabIndex={destaque?.parcela === p.id ? -1 : undefined}>
                {destaque?.parcela === p.id && <span className="selo-situacao quitado">{destaque.origem === "Notificações" ? "Aberta por Notificações" : "Aberta pelo Início"}</span>}
                <div className="parcela-topo">
                  <strong>
                    Parcela {p.parcela} de {p.parcelas} · {moeda(p.valor)}
                  </strong>
                  <span className={`selo-situacao ${p.baixadoEm ? "quitado" : p.data < hoje() ? "vencido" : "pendente"}`}>{situacao(p)}</span>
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
            <Icone nome="cash-coin" /> {a.parcelamentoId ? "Registrar pagamento parcial" : "Adicionar entrada"}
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
              {m.canceladoEm && ` · Cancelado em ${registro(m.canceladoEm)}${m.motivoDoCancelamento === "quitacao_desfeita" ? " (quitação desfeita)" : ""}`}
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
function PagamentoParcial({ acerto: a, inteiro = false, aoSalvar, aoCancelar }: { acerto: Acerto; inteiro?: boolean; aoSalvar: () => void; aoCancelar: () => void }) {
  // No conjunto, o limite é o que falta em todas as parcelas.
  const [restante, setRestante] = useState<string | null>(inteiro ? null : a.restante);
  useEffect(() => {
    if (!inteiro) return;
    listarParcelas(a.parcelamentoId!)
      .then((itens) => setRestante(somar(itens.map((p) => p.restante))))
      .catch((f) => setErro(mensagemDe(f)));
  }, [inteiro, a.parcelamentoId]);
  const recebe = a.tipo === "receber";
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
    if (restante !== null && Number(quantia) > Number(restante)) {
      setErro(`O valor não pode passar do que falta: ${moeda(restante)}.`);
      return;
    }
    setOcupado(true);
    try {
      if (inteiro) await registrarEntradaDoParcelamento(a.parcelamentoId!, { valor: quantia, data, observacao }, chave.current);
      else await registrarPagamentoDoAcerto(a.id, { valor: quantia, data, observacao }, chave.current);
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
        {a.parcela && !inteiro ? ` · parcela ${a.parcela}/${a.parcelas}` : ""}. {restante === null ? "Carregando…" : `Falta ${moeda(restante)}.`}
        {inteiro ? " A entrada abate as parcelas em aberto, da primeira em diante." : ""}
      </p>
      <label htmlFor="p-valor">{recebe ? "Valor recebido (R$)" : "Valor pago (R$)"}</label>
      <input id="p-valor" inputMode="decimal" autoComplete="off" placeholder="0,00" value={valor} onChange={(e) => setValor(e.target.value)} />
      <Calendario rotulo={recebe ? "Data do recebimento" : "Data do pagamento"} valor={data} aoMudar={setData} />
      <label htmlFor="p-observacao">Observação (opcional)</label>
      <input id="p-observacao" maxLength={200} autoComplete="off" value={observacao} onChange={(e) => setObservacao(e.target.value)} />
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      <button className="principal" disabled={ocupado || !valor.trim()}>
        {ocupado ? "Salvando…" : "Registrar entrada"}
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
function ExcluirParcela({ acerto: a, inteiro = false, aoConcluir, aoCancelar }: { acerto: Acerto; inteiro?: boolean; aoConcluir: (mensagem: string) => void; aoCancelar: () => void }) {
  const [parcelas, setParcelas] = useState<Acerto[] | null>(null);
  const [tudo, setTudo] = useState(inteiro);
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
      {inteiro && !parcelas && !erro && <p className="apoio">Carregando…</p>}
      {!inteiro && abertas.length > 0 && (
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
      {(!inteiro || parcelas) && (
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
      )}
    </>
  );
}

/** Resumo antes de pagar de uma vez tudo o que falta do parcelamento. */
function QuitarContrato({ acerto: a, aoSalvar, aoCancelar }: { acerto: Acerto; aoSalvar: () => void; aoCancelar: () => void }) {
  const [parcelas, setParcelas] = useState<Acerto[] | null>(null);
  const [erro, setErro] = useState<string | null>(null);

  useEffect(() => {
    listarParcelas(a.parcelamentoId!)
      .then(setParcelas)
      .catch((f) => setErro(mensagemDe(f)));
  }, [a.parcelamentoId]);

  if (!parcelas) return erro ? <p className="erro">{erro}</p> : <p className="apoio">Carregando…</p>;
  const pendentes = parcelas.filter((p) => !p.baixadoEm);
  const falta = somar(pendentes.map((p) => p.restante));
  const linhas: [string, string][] = [
    ["Valor total original", moeda(somar(parcelas.map((p) => p.valor)))],
    [a.tipo === "receber" ? "Já recebido" : "Já pago", moeda(somar(parcelas.map((p) => p.pago)))],
    ["Saldo restante", moeda(falta)],
    ["Parcelas pendentes", String(pendentes.length)],
  ];

  return (
    <>
      <dl className="dados-acerto">
        {linhas.map(([rotulo, valor]) => (
          <div key={rotulo} style={{ display: "contents" }}>
            <dt>{rotulo}</dt>
            <dd>{valor}</dd>
          </div>
        ))}
      </dl>
      {Number(falta) > 0 ? (
        <Confirmacao
          texto={`Será registrado ${moeda(falta)} como ${a.tipo === "receber" ? "recebido" : "pago"} e as ${pendentes.length} parcela(s) pendente(s) ficam quitadas. As já baixadas não mudam. Nenhum dinheiro é transferido.`}
          rotulo={`Quitar ${moeda(falta)}`}
          perigo={false}
          acao={async () => {
            await quitarParcelamento(a.parcelamentoId!);
            aoSalvar();
          }}
          aoCancelar={aoCancelar}
        />
      ) : (
        <p className="apoio">Não há saldo a quitar.</p>
      )}
    </>
  );
}

function Formulario({ acerto, inteiro = false, aoSalvar, aoCancelar }: { acerto: Acerto | null; inteiro?: boolean; aoSalvar: () => void; aoCancelar: () => void }) {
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
  /** Só na criação: o que já foi pago na hora. Vazio ou zero não registra nada. */
  const [entrada, setEntrada] = useState("");
  const parcelado = frequencia !== "avista";
  /** Presente quando se edita o parcelamento inteiro. */
  const [conjunto, setConjunto] = useState<Acerto[] | null>(null);
  const [ciente, setCiente] = useState(false);
  const parcelas = Number(quantidade);
  /** Pedido conferido, aguardando "Confirmar". Só na criação. */
  const [revisao, setRevisao] = useState<PedidoDeAcerto | null>(null);

  async function escolherAlcance(inteiro: boolean) {
    setErro(null);
    setCiente(false);
    if (!inteiro) {
      setConjunto(null);
      setFrequencia("avista");
      setForm((f) => ({ ...f, valor: acerto!.valor.replace(".", ","), data: acerto!.data }));
      return;
    }
    try {
      const todas = await listarParcelas(acerto!.parcelamentoId!);
      setConjunto(todas);
      setFrequencia(todas[0]?.frequencia ?? "mensal");
      setIntervalo(String(todas[0]?.intervaloDias ?? ""));
      setForm((f) => ({ ...f, valor: somar(todas.map((p) => p.valor)).replace(".", ","), data: todas.find((p) => !p.baixadoEm)?.data ?? f.data }));
    } catch (falha) {
      setErro(mensagemDe(falha));
    }
  }

  // Vindo de "Editar compromisso", o formulário já abre no parcelamento inteiro.
  useEffect(() => {
    if (inteiro) void escolherAlcance(true);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  async function enviar(e: React.FormEvent) {
    e.preventDefault();
    if (!form.tipo) return;
    setErro(null);
    const valor = valorEmReais(form.valor);
    if (!valor) {
      setErro("Informe um valor positivo em reais, como 1.200,50.");
      return;
    }
    if (!acerto && parcelado && !(Number.isInteger(parcelas) && parcelas >= 2 && parcelas <= 120)) {
      setErro("Informe de 2 a 120 parcelas.");
      return;
    }
    const dias = Number(intervalo);
    if (frequencia === "personalizado" && !(dias >= 1 && dias <= 365)) {
      setErro("Informe um intervalo de 1 a 365 dias.");
      return;
    }
    const entradaEmReais = !acerto && entrada.trim() ? valorEmReais(entrada) : null;
    if (!acerto && entrada.trim() && !entradaEmReais && Number(entrada.replace(/./g, "").replace(",", ".")) !== 0) {
      setErro("Informe a entrada como um valor positivo em reais, como 200,00, ou deixe em branco.");
      return;
    }
    if (entradaEmReais && Math.round(Number(entradaEmReais) * 100) >= Math.round(Number(valor) * 100)) {
      setErro("A entrada precisa ser menor que o valor total.");
      return;
    }
    const pedido: PedidoDeAcerto = { ...form, tipo: form.tipo, valor, ...(entradaEmReais ? { entrada: entradaEmReais } : {}), ...(parcelado ? { frequencia, ...(acerto ? {} : { parcelas }) } : {}), ...(frequencia === "personalizado" ? { intervaloDias: dias } : {}) };
    if (!acerto) {
      setRevisao(pedido);
      return;
    }
    await gravar(pedido);
  }

  async function gravar(pedido: PedidoDeAcerto) {
    setErro(null);
    setOcupado(true);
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

  if (revisao) {
    const total = revisao.parcelas ?? 1;
    const valores = dividir(revisao.valor, total);
    const linhas: [string, string][] = [
      ["Tipo", revisao.tipo === "pagar" ? "Tenho a pagar" : "Tenho a receber"],
      ["Pessoa", revisao.nome],
      ["Descrição", revisao.descricao],
      ["Categoria", categoria(revisao.categoria).nome],
      ["Total", moeda(revisao.valor)],
      ...(revisao.entrada
        ? ([
            ["Entrada", moeda(revisao.entrada)],
            ["Restante", moeda(String((Math.round(Number(revisao.valor) * 100) - Math.round(Number(revisao.entrada) * 100)) / 100))],
          ] as [string, string][])
        : []),
      ...(revisao.chavePix ? ([["Chave Pix", revisao.chavePix]] as [string, string][]) : []),
    ];
    return (
      <Revisao
        titulo="Revisar acerto"
        linhas={linhas}
        nota="Ao confirmar, o compromisso e seus vencimentos aparecem em Acertos. Nenhum dinheiro é transferido."
        confirmar="Confirmar registro"
        ocupado={ocupado}
        erro={erro}
        aoConfirmar={() => void gravar(revisao)}
        aoVoltar={() => {
          setErro(null);
          setRevisao(null);
        }}
      >
        <h3>{total > 1 ? "Parcelas e vencimentos" : "Pagamento e vencimento"}</h3>
        <ol className="revisao-parcelas" tabIndex={0} aria-label="Valores e vencimentos">
          {valores.map((v, i) => (
            <li key={i}>
              <span>
                {total > 1 && `Parcela ${i + 1} · `}
                {dia(total > 1 ? vencimentoDaParcela(revisao.data, i, frequencia, Number(intervalo)) : revisao.data)}
              </span>
              <strong>{moeda(v)}</strong>
            </li>
          ))}
        </ol>
      </Revisao>
    );
  }

  return (
    <form noValidate onSubmit={enviar}>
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
        <legend>Qual é o tipo de acerto?</legend>
        {(["pagar", "receber"] as const).map((t) => (
          <label key={t} className={form.tipo === t ? "escolha marcada" : "escolha"}>
            <input type="radio" name="tipo-do-acerto" disabled={Boolean(acerto?.parcelamentoId)} checked={form.tipo === t} onChange={() => setForm({ ...form, tipo: t })} />
            <span>
              <strong>{t === "pagar" ? "Tenho a pagar" : "Tenho a receber"}</strong>
              <small>{t === "pagar" ? "Devo dinheiro a alguém." : "Alguém me deve dinheiro."}</small>
            </span>
          </label>
        ))}
      </fieldset>
      {acerto?.parcelamentoId && <p className="apoio">Parcelamento não muda de tipo. Para trocar, exclua as parcelas em aberto e registre um novo acerto.</p>}
      <label htmlFor="a-nome">Pessoa</label>
      <input id="a-nome" maxLength={80} autoComplete="off" value={form.nome} onChange={(e) => setForm({ ...form, nome: e.target.value })} />
      <label htmlFor="a-descricao">Do que se trata?</label>
      <input id="a-descricao" maxLength={200} placeholder="Ex.: empréstimo" value={form.descricao} onChange={(e) => setForm({ ...form, descricao: e.target.value })} />
      <label htmlFor="a-valor">{acerto && !conjunto ? "Valor (R$)" : "Qual é o valor total? (R$)"}</label>
      <input id="a-valor" inputMode="decimal" autoComplete="off" placeholder="0,00" value={form.valor} onChange={(e) => setForm({ ...form, valor: e.target.value })} />
      {!acerto && (
        <fieldset>
          <legend>Como será o pagamento?</legend>
          {[false, true].map((emParcelas) => (
            <label key={String(emParcelas)} className={parcelado === emParcelas ? "escolha marcada" : "escolha"}>
              <input type="radio" name="forma-do-acerto" checked={parcelado === emParcelas} onChange={() => setFrequencia(emParcelas ? "mensal" : "avista")} />
              <span>{emParcelas ? "Parcelado" : "À vista"}</span>
            </label>
          ))}
        </fieldset>
      )}
      {!acerto && (
        <>
          <label htmlFor="a-entrada">Valor de entrada (R$, opcional)</label>
          <input id="a-entrada" inputMode="decimal" autoComplete="off" placeholder="0,00" value={entrada} onChange={(e) => setEntrada(e.target.value)} />
          <p className="apoio">O que já foi pago agora. Fica registrado como pagamento no histórico e abate o restante.</p>
        </>
      )}
      {parcelado && (
        <>
          <label htmlFor="a-frequencia">De quanto em quanto tempo</label>
          <select id="a-frequencia" value={frequencia} onChange={(e) => setFrequencia(e.target.value as FrequenciaDeAcerto)}>
            {FREQUENCIAS.filter((f) => f.valor !== "avista").map((f) => (
              <option key={f.valor} value={f.valor}>
                {f.nome}
              </option>
            ))}
          </select>
          {!acerto && (
          <>
          <label htmlFor="a-parcelas">Quantidade de parcelas</label>
          <input id="a-parcelas" inputMode="numeric" autoComplete="off" value={quantidade} onChange={(e) => setQuantidade(e.target.value.replace(/\D/g, "").slice(0, 3))} />
          </>
          )}
          {frequencia === "personalizado" && (
            <>
              <label htmlFor="a-intervalo">De quantos em quantos dias</label>
              <input id="a-intervalo" inputMode="numeric" autoComplete="off" value={intervalo} onChange={(e) => setIntervalo(e.target.value.replace(/\D/g, "").slice(0, 3))} />
            </>
          )}
          {!acerto && parcelas > 1 && valorEmReais(form.valor) && (
            <p className="apoio" role="status">
              {parcelas} parcelas {frequencia === "personalizado" ? (intervalo ? `a cada ${intervalo} dia(s),` : "") : FREQUENCIAS.find((f) => f.valor === frequencia)!.entre} de cerca de {moeda(String(Number(valorEmReais(form.valor)) / parcelas))}. A soma é exatamente o valor total.
            </p>
          )}
        </>
      )}
      <Calendario rotulo={conjunto ? "Vencimento da próxima parcela em aberto" : parcelado ? "Data da primeira parcela" : "Data de vencimento"} permiteFuturo valor={form.data} aoMudar={(data) => setForm({ ...form, data })} />
      <SeletorDeCategoria compacto valor={form.categoria} aoMudar={(c) => setForm({ ...form, categoria: c })} />
      {/* Já preenchida (edição), a chave aparece aberta para não passar despercebida. */}
      <details className="opcionais" open={acerto?.chavePix ? true : undefined}>
        <summary>Detalhes opcionais</summary>
        <label htmlFor="a-pix">Chave Pix (opcional)</label>
        <input id="a-pix" maxLength={140} autoComplete="off" autoCapitalize="off" spellCheck={false} value={form.chavePix} onChange={(e) => setForm({ ...form, chavePix: e.target.value })} />
      </details>
      {conjunto && (
        <>
          <p className="apoio">
            Mudam {conjunto.filter((p) => !p.baixadoEm).length} parcela(s) em aberto. {conjunto.filter((p) => p.baixadoEm).length} baixada(s) ficam como estão. Se o
            total mudar, o que falta é redividido; se a data ou a frequência mudar, as próximas são remarcadas.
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
        {ocupado ? "Salvando…" : acerto ? "Salvar alterações" : "Revisar acerto"}
      </button>
      <button type="button" className="secundario" onClick={aoCancelar}>
        Cancelar
      </button>
    </form>
  );
}
