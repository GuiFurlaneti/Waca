import { useEffect, useRef, useState } from "react";
import { baixarAcerto, criarAcerto, editarAcerto, editarParcelamento, excluirAcerto, excluirParcelamento, listarAcertos, listarParcelas, type Acerto, type FiltroDeAcertos, type PedidoDeAcerto, type VisaoDosAcertos } from "../api";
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
const parcelaDe = (a: Acerto) => (a.parcela ? `${a.tipo === "receber" ? "Recebimento" : "Pagamento"} — Parcela ${a.parcela}/${a.parcelas}` : null);
const progresso = (a: Acerto) => `${a.parcelasBaixadas} de ${a.parcelas} parcelas baixadas`;
const somar = (itens: Acerto[]) => String(itens.reduce((s, a) => s + Math.round(Number(a.valor) * 100), 0) / 100);

type Janela =
  | { tipo: "novo" }
  | { tipo: "editar" | "detalhes" | "baixar" | "excluir"; acerto: Acerto };

/** Pendências individuais da própria pessoa, sem relação com Waquinhas ou Rats. Os totais vêm do servidor. */
export function Acertos() {
  const [filtro, setFiltro] = useState<{ aba: FiltroDeAcertos; pagina: number; tamanho: number }>({ aba: "todos", pagina: 1, tamanho: 10 });
  const [dados, setDados] = useState<VisaoDosAcertos | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [janela, setJanela] = useState<Janela | null>(null);
  const [versao, setVersao] = useState(0);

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

  function concluir(mensagem: string) {
    setJanela(null);
    setAviso(mensagem);
    setVersao((v) => v + 1);
  }

  const liquido = Number(dados?.liquido ?? 0);

  return (
    <main className="pagina">
      <Cabecalho />
      <p className="voltar">
        <a href="#/waquinhas">
          <Icone nome="arrow-left" /> Waquinhas
        </a>
      </p>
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
            <li key={a.id}>
              <button type="button" className="acerto-linha" onClick={() => setJanela({ tipo: "detalhes", acerto: a })}>
                <IconeDaCategoria codigo={a.categoria} />
                <span className="acerto-corpo">
                  <strong>{a.nome}</strong>
                  {a.parcela && (
                    <span className="apoio">
                      {parcelaDe(a)} · {progresso(a)}
                    </span>
                  )}
                  <span className="apoio">{a.descricao.length > 60 ? `${a.descricao.slice(0, 60)}…` : a.descricao}</span>
                  <span className="apoio">
                    {dia(a.data)} · {categoria(a.categoria).nome} · {a.baixadoEm ? `Baixado em ${registro(a.baixadoEm)}` : "Em aberto"}
                  </span>
                </span>
                <span className="acerto-valor">
                  <strong>{moeda(a.valor)}</strong>
                  <span className={`selo-acerto ${a.baixadoEm ? "baixado" : a.tipo}`}>{rotuloDoTipo(a)}</span>
                </span>
              </button>
              {!a.baixadoEm && (
                <div className="acoes">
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
        <Modal titulo={janela.tipo === "novo" ? "Novo acerto" : "Editar acerto"} aoFechar={() => setJanela(null)}>
          <Formulario
            acerto={janela.tipo === "editar" ? janela.acerto : null}
            aoCancelar={() => setJanela(null)}
            aoSalvar={() => concluir(janela.tipo === "novo" ? "Acerto registrado." : "Acerto atualizado.")}
          />
        </Modal>
      )}
      {janela?.tipo === "detalhes" && (
        <Modal titulo={janela.acerto.nome} aoFechar={() => setJanela(null)}>
          <Detalhes acerto={janela.acerto} aoExcluir={() => setJanela({ tipo: "excluir", acerto: janela.acerto })} />
        </Modal>
      )}
      {janela?.tipo === "excluir" && janela.acerto.parcelamentoId && (
        <Modal titulo="Excluir parcela" aoFechar={() => setJanela(null)}>
          <ExcluirParcela acerto={janela.acerto} aoConcluir={concluir} aoCancelar={() => setJanela(null)} />
        </Modal>
      )}
      {(janela?.tipo === "baixar" || (janela?.tipo === "excluir" && !janela.acerto.parcelamentoId)) && (
        <Modal titulo={janela.tipo === "baixar" ? "Dar baixa" : "Excluir acerto"} aoFechar={() => setJanela(null)}>
          <Confirmacao
            texto={
              janela.tipo === "baixar"
                ? `Confirmar que "${janela.acerto.descricao}" (${moeda(janela.acerto.valor)}, ${janela.acerto.nome}) foi quitado? O registro sai dos totais e fica no histórico.`
                : `Excluir "${janela.acerto.descricao}" (${moeda(janela.acerto.valor)}, ${janela.acerto.nome})? Ele sai das listas, do histórico e dos totais.`
            }
            rotulo={janela.tipo === "baixar" ? "Confirmar baixa" : "Confirmar exclusão"}
            perigo={janela.tipo === "excluir"}
            acao={async () => {
              if (janela.tipo === "baixar") await baixarAcerto(janela.acerto.id);
              else await excluirAcerto(janela.acerto.id);
              concluir(janela.tipo === "baixar" ? "Baixa registrada." : "Acerto excluído.");
            }}
            aoCancelar={() => setJanela(null)}
          />
        </Modal>
      )}
    </main>
  );
}

function Detalhes({ acerto: a, aoExcluir }: { acerto: Acerto; aoExcluir: () => void }) {
  const linhas: [string, string | null][] = [
    ["Tipo", a.tipo === "receber" ? "Tenho a receber" : "Tenho a pagar"],
    ["Parcela", a.parcela ? `${a.parcela}/${a.parcelas} · ${progresso(a)}` : null],
    ["Valor", moeda(a.valor)],
    ["Descrição", a.descricao],
    ["Data", dia(a.data)],
    ["Categoria", categoria(a.categoria).nome],
    ["Chave PIX", a.chavePix],
    ["Situação", a.baixadoEm ? "Baixado" : "Em aberto"],
    ["Baixa em", a.baixadoEm ? registro(a.baixadoEm) : null],
    ["Cadastrado em", registro(a.criadoEm)],
    ["Atualizado em", a.atualizadoEm !== a.criadoEm ? registro(a.atualizadoEm) : null],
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
      {a.baixadoEm && (
        <button type="button" className="secundario" onClick={aoExcluir}>
          <Icone nome="trash" /> Excluir
        </button>
      )}
    </>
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
            ? `Serão excluídas ${abertas.length} parcela(s) em aberto, somando ${moeda(somar(abertas))}. ${baixadas} parcela(s) baixada(s) continuam no histórico.`
            : `Excluir a parcela ${a.parcela}/${a.parcelas} (${moeda(a.valor)}, vencimento ${dia(a.data)})? As outras parcelas não mudam.`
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
  const [parcelado, setParcelado] = useState(false);
  const [quantidade, setQuantidade] = useState("");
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
      setForm((f) => ({ ...f, valor: somar(todas).replace(".", ","), data: todas.find((p) => !p.baixadoEm)?.data ?? f.data }));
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
    if (parcelado && !(Number.isInteger(parcelas) && parcelas >= 1 && parcelas <= 120)) {
      setErro("Informe de 1 a 120 parcelas.");
      return;
    }
    setOcupado(true);
    const pedido: PedidoDeAcerto = { ...form, tipo: form.tipo, valor, ...(parcelado ? { parcelas } : {}) };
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
        <fieldset>
          <legend>Forma de registro</legend>
          {[false, true].map((p) => (
            <label key={String(p)} className="opcao">
              <input type="radio" name="forma-do-acerto" checked={parcelado === p} onChange={() => setParcelado(p)} />
              {p ? "Parcelado" : "À vista"}
            </label>
          ))}
        </fieldset>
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
          {parcelas > 1 && valorEmReais(form.valor) && (
            <p className="apoio" role="status">
              {parcelas} parcelas mensais de cerca de {moeda(String(Number(valorEmReais(form.valor)) / parcelas))}. A soma é exatamente o valor total.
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
            total mudar, o que falta é redividido; se a data mudar, as próximas são remarcadas mês a mês.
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
