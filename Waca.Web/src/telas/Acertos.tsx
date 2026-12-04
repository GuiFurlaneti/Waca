import { useEffect, useRef, useState } from "react";
import { baixarAcerto, criarAcerto, editarAcerto, excluirAcerto, listarAcertos, type Acerto, type FiltroDeAcertos, type PedidoDeAcerto, type VisaoDosAcertos } from "../api";
import { Cabecalho } from "../componentes/Cabecalho";
import { Calendario } from "../componentes/Calendario";
import { categoria, IconeDaCategoria, SeletorDeCategoria } from "../componentes/Categorias";
import { decimal, dia, hoje, moeda, registro } from "../componentes/Formato";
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
      {(janela?.tipo === "baixar" || janela?.tipo === "excluir") && (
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

  async function enviar(e: React.FormEvent) {
    e.preventDefault();
    if (!form.tipo) return;
    setErro(null);
    setOcupado(true);
    const pedido: PedidoDeAcerto = { ...form, tipo: form.tipo, valor: decimal(form.valor) };
    try {
      if (acerto) await editarAcerto(acerto.id, pedido);
      else await criarAcerto(pedido, chave.current);
      aoSalvar();
    } catch (f) {
      setErro(mensagemDe(f));
      setOcupado(false);
    }
  }

  return (
    <form noValidate onSubmit={enviar}>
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
      <label htmlFor="a-valor">Valor (R$)</label>
      <input id="a-valor" inputMode="decimal" autoComplete="off" placeholder="0,00" value={form.valor} onChange={(e) => setForm({ ...form, valor: e.target.value })} />
      <Calendario rotulo="Data" valor={form.data} aoMudar={(data) => setForm({ ...form, data })} />
      <SeletorDeCategoria valor={form.categoria} aoMudar={(c) => setForm({ ...form, categoria: c })} />
      <label htmlFor="a-pix">Chave PIX da pessoa (opcional)</label>
      <input id="a-pix" maxLength={140} autoComplete="off" autoCapitalize="off" spellCheck={false} value={form.chavePix} onChange={(e) => setForm({ ...form, chavePix: e.target.value })} />
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      <button className="principal" disabled={ocupado || !form.tipo || !form.nome.trim() || !form.descricao.trim() || !form.valor.trim() || !form.categoria}>
        {ocupado ? "Salvando…" : acerto ? "Salvar" : "Registrar"}
      </button>
      <button type="button" className="secundario" onClick={aoCancelar}>
        Cancelar
      </button>
    </form>
  );
}
