import { useEffect, useRef, useState } from "react";
import { Modal } from "./Modal";
import { Icone } from "./Icone";
import { editarRegistro, entrarComMinhaCota, excluirRegistro, listarRegistros, obterCabecalho, registrarPagamento, type RegistroDePagamento, type VisaoDosRegistros } from "../api";
import { Revisao } from "./Revisao";
import { mensagemDe } from "../mensagens";
import { Calendario } from "./Calendario";
import { CATEGORIAS, categoria, IconeDaCategoria } from "./Categorias";
import { Paginacao } from "./Paginacao";
import { decimal, dia, hoje, moeda, nomeProprio, registro, valorEmReais } from "./Formato";

type Formulario = { id: string | null; participacaoId: string; titulo: string; valor: string; data: string };
const novo = (participacaoId: string): Formulario => ({ id: null, participacaoId, titulo: "", valor: "", data: hoje() });

/** Opção "eu" de quem criou a Waquinha e ainda não tem cota. */
const EU_SEM_COTA = "eu-sem-cota";
const criadorSemCota = (d: VisaoDosRegistros) => d.souCriador && !d.minhaParticipacaoId;

/** Pagamentos de uma Waquinha: lançamento direto (sem aprovação), correção e exclusão conforme a permissão. */
export function Pagamentos({ vaquinhaId, aoMudar }: { vaquinhaId: string; aoMudar: () => void }) {
  const [dados, setDados] = useState<VisaoDosRegistros | null>(null);
  const [form, setForm] = useState<Formulario | null>(null);
  const [excluindo, setExcluindo] = useState<string | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);
  const [filtro, setFiltro] = useState({ busca: "", categoria: "", pagina: 1 });

  const carregar = () =>
    listarRegistros(vaquinhaId, filtro)
      .then(setDados)
      .catch((f) => setErro(mensagemDe(f)));

  useEffect(() => {
    void carregar();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [vaquinhaId, filtro]);

  async function executar(acao: () => Promise<void>, sucesso: string) {
    setErro(null);
    setAviso(null);
    setOcupado(true);
    try {
      await acao();
      setExcluindo(null);
      setAviso(sucesso);
      await carregar();
      aoMudar();
    } catch (f) {
      setErro(mensagemDe(f));
    } finally {
      setOcupado(false);
    }
  }

  const editar = (r: RegistroDePagamento) =>
    setForm({ id: r.id, participacaoId: r.participacaoId, titulo: r.titulo, valor: r.valor.replace(".", ","), data: r.data });

  return (
    <>
      {aviso && (
        <p className="dica" role="status">
          {aviso}
        </p>
      )}
      {dados && dados.podeRegistrarPara.length === 0 && !dados.souCriador && (
        <p className="apoio">
          {dados.somenteCriadorRegistra ? "Só administradores registram pagamentos nesta Waquinha." : "Cada participante registra os próprios pagamentos."}
        </p>
      )}

      {form && dados && (
        <Modal titulo={form.id ? "Editar contribuição" : "Registrar contribuição"} aoFechar={() => setForm(null)}>
          <FormularioDePagamento
            vaquinhaId={vaquinhaId}
            dados={dados}
            inicial={form}
            aoCancelar={() => setForm(null)}
            aoSalvar={async (mensagem) => {
              setForm(null);
              setAviso(mensagem);
              await carregar();
              aoMudar();
            }}
          />
        </Modal>
      )}
      {!form && erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}

      <div className="filtros">
        <input type="search" aria-label="Buscar pagamento" placeholder="Buscar por título" maxLength={80} value={filtro.busca} onChange={(e) => setFiltro({ ...filtro, busca: e.target.value, pagina: 1 })} />
        {dados && !dados.categoria && (
        <select aria-label="Filtrar por categoria" value={filtro.categoria} onChange={(e) => setFiltro({ ...filtro, categoria: e.target.value, pagina: 1 })}>
          <option value="">Todas as categorias</option>
          {CATEGORIAS.map((c) => (
            <option key={c.codigo} value={c.codigo}>
              {c.nome}
            </option>
          ))}
        </select>
        )}
      </div>

      {dados && dados.itens.length === 0 && <p className="vazio">{filtro.busca || filtro.categoria ? "Nenhum pagamento com esse filtro." : "Nenhum pagamento registrado."}</p>}
      <ul className="lista">
        {dados?.itens.map((r) => (
          <li key={r.id} className={r.excluidoEm ? "item registro excluido" : "item registro"}>
            <IconeDaCategoria codigo={r.categoria} />
            <div className="registro-corpo">
              <strong>{r.titulo}</strong>
              <span className="apoio">
                {categoria(r.categoria).nome} · {dia(r.data)}
                {dados.souCriador ? ` · ${nomeProprio(r.participante)}` : ""}
              </span>
              <span className="apoio">
                {r.corrigido ? "Corrigido" : "Registrado"} por {nomeProprio(r.registradoPor)} em {registro(r.registradoEm)}
                {r.efetivadoPelaRegra ? " · efetivado pelo fim da aprovação" : ""}
              </span>
              {r.versoesAnteriores.length > 0 && (
                <details className="apoio">
                  <summary>Antes da correção</summary>
                  <ul>
                    {r.versoesAnteriores.map((v, i) => (
                      <li key={v.registradoEm}>
                        {i === 0 ? "Registro original" : "Correção"} por {nomeProprio(v.registradoPor)} em {registro(v.registradoEm)}: {v.titulo} · {moeda(v.valor)} · {dia(v.data)} · {categoria(v.categoria).nome}
                      </li>
                    ))}
                  </ul>
                </details>
              )}
              {r.excluidoEm && (
                <span className="etiqueta revogado">
                  {r.substituido ? "Substituído por correção" : "Excluído"} em {registro(r.excluidoEm)}
                </span>
              )}
              {r.possoAlterar &&
                (excluindo === r.id ? (
                  <div className="acoes acoes-do-registro">
                    <button className="perigo" disabled={ocupado} onClick={() => void executar(() => excluirRegistro(vaquinhaId, r.id), "Pagamento excluído. Ele continua no histórico.")}>
                      Confirmar exclusão
                    </button>
                    <button className="secundario" onClick={() => setExcluindo(null)}>
                      Voltar
                    </button>
                  </div>
                ) : (
                  <div className="acoes acoes-do-registro">
                    <button className="secundario" onClick={() => editar(r)}>
                      <Icone nome="pencil" /> Editar
                    </button>
                    <button className="secundario" onClick={() => setExcluindo(r.id)}>
                      <Icone nome="trash" /> Excluir
                    </button>
                  </div>
                ))}
            </div>
            <strong className="valor-linha">{moeda(r.valor)}</strong>
          </li>
        ))}
      </ul>
      {dados && <Paginacao pagina={dados.pagina} total={dados.total} totalDePaginas={dados.totalDePaginas} aoMudar={(pagina) => setFiltro({ ...filtro, pagina })} />}
    </>
  );
}

function FormularioDePagamento({
  vaquinhaId,
  dados,
  inicial,
  aoSalvar,
  aoCancelar,
  aoEntrar,
}: {
  vaquinhaId: string;
  dados: VisaoDosRegistros;
  inicial: Formulario;
  aoSalvar: (mensagem: string) => Promise<void>;
  aoCancelar: () => void;
  /** Chamado quando a cota do criador é gravada, mesmo que o pagamento falhe depois. */
  aoEntrar?: () => void;
}) {
  const [form, setForm] = useState(inicial);
  const [erro, setErro] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);
  const chave = useRef<string>(crypto.randomUUID());
  const destino = dados.podeRegistrarPara.find((p) => p.participacaoId === form.participacaoId);

  const [revisando, setRevisando] = useState(false);

  const entrando = form.participacaoId === EU_SEM_COTA;
  const [cota, setCota] = useState("");
  const minhaNova = useRef<string | null>(null);
  const cotaEmReais = valorEmReais(cota);
  const passaDaCota = entrando && !!cotaEmReais && Number(decimal(form.valor)) > Number(cotaEmReais);

  // Sugere a cota por participante, se houver; a pessoa pode trocar.
  useEffect(() => {
    if (!entrando) return;
    obterCabecalho("waquinha", vaquinhaId)
      .then((c) => setCota((atual) => atual || (c.cotaPorParticipante?.replace(".", ",") ?? "")))
      .catch(() => {});
  }, [entrando, vaquinhaId]);

  /** Grava a cota uma vez só e devolve a participação criada; repetir o envio reaproveita a mesma. */
  async function participacaoDoCriador(): Promise<string> {
    if (!minhaNova.current) {
      await entrarComMinhaCota(vaquinhaId, cotaEmReais!);
      aoEntrar?.();
      minhaNova.current = (await listarRegistros(vaquinhaId, { tamanho: 1 })).minhaParticipacaoId;
    }
    return minhaNova.current!;
  }

  async function enviar(e: React.FormEvent) {
    e.preventDefault();
    setErro(null);
    // Registro novo passa pela revisão; correção grava direto.
    if (!form.id) setRevisando(true);
    else await gravar();
  }

  async function gravar() {
    setErro(null);
    setOcupado(true);
    try {
      const participacaoId = entrando ? await participacaoDoCriador() : form.participacaoId;
      const pedido = { participacaoId, titulo: form.titulo.trim(), valor: decimal(form.valor), data: form.data };
      if (form.id) await editarRegistro(vaquinhaId, form.id, pedido);
      else await registrarPagamento(vaquinhaId, pedido, chave.current);
      await aoSalvar(form.id ? "Pagamento corrigido. O anterior continua no histórico." : "Pagamento registrado.");
    } catch (f) {
      setErro(mensagemDe(f));
      setOcupado(false);
    }
  }

  if (revisando)
    return (
      <Revisao
        titulo="Revisar contribuição"
        linhas={[
          ["Quem pagou", destino && destino.participacaoId !== dados.minhaParticipacaoId ? nomeProprio(destino.nome) : "Você"],
          ...(entrando ? [["Sua contribuição combinada", moeda(cotaEmReais!)] as [string, string]] : []),
          ["Título", form.titulo.trim()],
          ["Valor", moeda(decimal(form.valor))],
          ["Data do pagamento", dia(form.data)],
        ]}
        nota={`Ao confirmar, a contribuição conta no total do grupo.${entrando ? " Sua contribuição combinada entra no total." : ""} Nenhum dinheiro é transferido.`}
        confirmar="Confirmar contribuição"
        ocupado={ocupado}
        erro={erro}
        aoConfirmar={() => void gravar()}
        aoVoltar={() => {
          setErro(null);
          setRevisando(false);
        }}
      />
    );

  return (
    <form noValidate onSubmit={enviar}>
      {!form.id && dados.souCriador && (
        <>
          <label htmlFor="pg-quem">Quem pagou</label>
          <select id="pg-quem" value={form.participacaoId} onChange={(e) => setForm({ ...form, participacaoId: e.target.value })}>
            <option value="">Escolha…</option>
            {criadorSemCota(dados) && <option value={EU_SEM_COTA}>Você (definir sua contribuição)</option>}
            {dados.podeRegistrarPara.map((p) => (
              <option key={p.participacaoId} value={p.participacaoId}>
                {nomeProprio(p.nome)}
                {p.participacaoId === dados.minhaParticipacaoId ? " (você)" : ""}
              </option>
            ))}
          </select>
          {entrando && (
            <>
              <label htmlFor="pg-cota">Sua contribuição combinada (R$)</label>
              <input id="pg-cota" inputMode="decimal" autoComplete="off" placeholder="Ex.: 120,00" value={cota} onChange={(e) => setCota(e.target.value)} />
              <p className="apoio">Quanto você combinou de pagar. Esse valor entra no total combinado.</p>
              {cotaEmReais === null && <p className="erro">Use um valor positivo em reais, como 1.200,50.</p>}
            </>
          )}
        </>
      )}
      <label htmlFor="pg-titulo">Título</label>
      <input id="pg-titulo" maxLength={80} placeholder="Ex.: Parcela do aluguel da casa" value={form.titulo} onChange={(e) => setForm({ ...form, titulo: e.target.value })} />
      <label htmlFor="pg-valor">Valor (R$)</label>
      <input id="pg-valor" inputMode="decimal" autoComplete="off" value={form.valor} onChange={(e) => setForm({ ...form, valor: e.target.value })} />
      {destino && !form.id && <p className="apoio">Falta da contribuição: {moeda(destino.disponivel)}</p>}
      {passaDaCota && <p className="erro">O pagamento não pode passar da sua contribuição combinada.</p>}
      <Calendario rotulo="Data do pagamento" valor={form.data} aoMudar={(data) => setForm({ ...form, data })} />
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      <button className="principal" disabled={ocupado || !form.participacaoId || !form.titulo.trim() || !form.valor.trim() || (entrando && (!cotaEmReais || passaDaCota))}>
        {ocupado ? "Salvando…" : form.id ? "Salvar correção" : "Revisar contribuição"}
      </button>
      <button type="button" className="secundario" onClick={aoCancelar}>
        Cancelar
      </button>
    </form>
  );
}

/** Botão do topo: só aparece para quem pode registrar nesta Waquinha e abre o mesmo formulário. */
export function BotaoRegistrarPagamento({ vaquinhaId, versao, aoRegistrar }: { vaquinhaId: string; versao: number; aoRegistrar: () => void }) {
  const [dados, setDados] = useState<VisaoDosRegistros | null>(null);
  const [aberto, setAberto] = useState(false);
  const [aviso, setAviso] = useState<string | null>(null);
  const entrou = useRef(false);

  const carregar = () =>
    listarRegistros(vaquinhaId, { tamanho: 1 })
      .then((d) => (setDados(d), d))
      .catch((f) => (setAviso(mensagemDe(f)), null));

  useEffect(() => {
    void carregar();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [vaquinhaId, versao]);

  if (!dados || (dados.podeRegistrarPara.length === 0 && !criadorSemCota(dados))) return aviso ? <p className="apoio">{aviso}</p> : null;

  // Se a cota foi gravada mas o pagamento não, a tela precisa mostrar a cota ao fechar.
  const fechar = () => {
    setAberto(false);
    if (entrou.current) aoRegistrar();
    entrou.current = false;
  };
  const unico = criadorSemCota(dados)
    ? dados.podeRegistrarPara.length === 0 ? EU_SEM_COTA : ""
    : dados.podeRegistrarPara.length === 1 ? dados.podeRegistrarPara[0]!.participacaoId : "";

  return (
    <>
      <button
        type="button"
        className="principal acao-do-grupo"
        onClick={() => {
          setAviso(null);
          // Busca de novo para mostrar o que falta da cota neste momento.
          void carregar().then((d) => d && setAberto(true));
        }}
      >
        <Icone nome="plus-lg" /> Registrar contribuição
      </button>
      {aviso && (
        <p className="dica" role="status">
          {aviso}
        </p>
      )}
      {aberto && (
        <Modal titulo="Registrar contribuição" aoFechar={fechar}>
          <FormularioDePagamento
            vaquinhaId={vaquinhaId}
            dados={dados}
            inicial={novo(unico)}
            aoCancelar={fechar}
            aoEntrar={() => (entrou.current = true)}
            aoSalvar={async (mensagem) => {
              entrou.current = false;
              setAberto(false);
              setAviso(mensagem);
              aoRegistrar();
            }}
          />
        </Modal>
      )}
    </>
  );
}
