import { useEffect, useState } from "react";
import {
  alterarCota,
  editarGrupo,
  listarParticipantes,
  obterCabecalho,
  urlDaImagemDoGrupo,
  type CabecalhoDoGrupo as Dados,
  type Participante,
  type TipoDeGrupo,
} from "../api";
import { mensagemDe } from "../mensagens";
import { lerComoBase64 } from "./Arquivo";
import { categoria as dadosDaCategoria, SeletorDeCategoria } from "./Categorias";
import { BotaoDeConvite } from "./ConviteDoGrupo";
import { EnvioDeImagem } from "./EnvioDeImagem";
import { ExcluirGrupo } from "./ExcluirGrupo";
import { decimal, moeda, nomeProprio, titulo, valorEmReais } from "./Formato";
import { Icone, IconeDoTipo } from "./Icone";
import { Modal } from "./Modal";
import { BotaoDeResumo } from "./ResumoDaWaquinha";
import { CamposDoPlano, faltaConfirmar, planoInvalido, type Plano } from "./PlanoDaWaquinha";

/**
 * Topo das telas de detalhe, igual para Waquinha e Rats: imagem, nome, descrição, participantes, total, ações e o
 * lápis de edição (só para o criador). `versao` muda quando algo do grupo muda.
 */
export function CabecalhoDoGrupo({
  tipo,
  id,
  versao,
  aoEditar,
  children,
}: {
  tipo: TipoDeGrupo;
  id: string;
  versao: number;
  aoEditar: () => void;
  children?: React.ReactNode;
}) {
  const [dados, setDados] = useState<Dados | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [editando, setEditando] = useState(false);
  const [imagem, setImagem] = useState(() => Date.now());

  const carregar = () =>
    obterCabecalho(tipo, id)
      .then(setDados)
      .catch((f) => setErro(mensagemDe(f)));

  useEffect(() => {
    void carregar();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [tipo, id, versao]);

  if (!dados) return erro ? <p className="erro">{erro}</p> : <p className="apoio">Carregando…</p>;
  const nome = titulo(dados.nome);

  return (
    <header className="identidade">
      {dados.temImagem && <img className="capa" src={urlDaImagemDoGrupo(tipo, id, imagem)} alt="" />}
      <div className="identidade-topo">
        {!dados.temImagem && (
          <span className="icone-categoria">
            <IconeDoTipo tipo={tipo} />
          </span>
        )}
        <div>
          <h1>{nome}</h1>
          <span className="apoio">
            <IconeDoTipo tipo={tipo} /> {tipo === "rats" ? "Rats" : "Waquinha"}
            {dados.souCriador ? " · você criou" : ""}
            {dados.categoria ? ` · ${dadosDaCategoria(dados.categoria).nome}` : ""}
          </span>
        </div>
        {dados.souCriador && (
          <button type="button" className="lapis" onClick={() => setEditando(true)} aria-label="Editar o grupo" title="Editar">
            <Icone nome="pencil" />
          </button>
        )}
        {tipo === "rats" ? (
          <BotaoDeConvite tipo={tipo} id={id} nome={nome} />
        ) : (
          <span className="acoes-empilhadas">
            {dados.souCriador && <BotaoDeConvite tipo={tipo} id={id} nome={nome} />}
            <BotaoDeResumo id={id} dados={dados} imagem={imagem} />
          </span>
        )}
      </div>
      {dados.descricao && <p className="descricao">{dados.descricao}</p>}
      <div className={`resumo-com-acao ${tipo}`}>
      <dl className="resumo-grupo">
        <div>
          <dt>
            <Icone nome="people" /> Participantes
          </dt>
          <dd>{dados.participantes}</dd>
        </div>
        <div>
          <dt>
            <Icone nome="cash-stack" /> {tipo === "rats" ? "Total em despesas" : "Total combinado"}
          </dt>
          <dd>{moeda(dados.total)}</dd>
        </div>
        {dados.valorProspectado && (
          <>
            <div>
              <dt>
                <Icone nome="cash-coin" /> Valor prospectado
              </dt>
              <dd>{moeda(dados.valorProspectado)}</dd>
            </div>
            <div>
              <dt>
                <Icone nome="check2-circle" /> Arrecadado
              </dt>
              <dd>{moeda(dados.arrecadado ?? "0")}</dd>
            </div>
          </>
        )}
      </dl>
      {children}
      </div>
      {dados.cotaPorParticipante && <p className="apoio">Cota por participante: {moeda(dados.cotaPorParticipante)}</p>}
      {editando && (
        <Modal titulo={tipo === "rats" ? "Editar Rats" : "Editar Waquinha"} aoFechar={() => setEditando(false)}>
          <Edicao
            tipo={tipo}
            id={id}
            dados={dados}
            aoCancelar={() => setEditando(false)}
            aoSalvar={async () => {
              setEditando(false);
              setImagem(Date.now());
              await carregar();
              aoEditar();
            }}
          />
        </Modal>
      )}
    </header>
  );
}

/** Nada é gravado antes de "Salvar"; fechar ou cancelar descarta tudo. */
function Edicao({ tipo, id, dados, aoCancelar, aoSalvar }: { tipo: TipoDeGrupo; id: string; dados: Dados; aoCancelar: () => void; aoSalvar: () => Promise<void> }) {
  const [nome, setNome] = useState(dados.nome);
  const [descricao, setDescricao] = useState(dados.descricao ?? "");
  const [categoria, setCategoria] = useState(dados.categoria ?? "");
  const [arquivo, setArquivo] = useState<File | null>(null);
  const [remover, setRemover] = useState(false);
  const [participantes, setParticipantes] = useState<Participante[]>([]);
  const [cotas, setCotas] = useState<Record<string, string>>({});
  const [plano, setPlano] = useState<Plano>({
    meta: dados.valorProspectado?.replace(".", ",") ?? "",
    cota: dados.cotaPorParticipante?.replace(".", ",") ?? "",
    previstos: "",
    // O que já está gravado foi confirmado antes; mudar um número pede nova confirmação.
    confirmado: true,
  });
  const [erro, setErro] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);

  useEffect(() => {
    if (tipo !== "waquinha") return;
    listarParticipantes(id)
      .then((r) => {
        setParticipantes(r.itens);
        if (r.itens.length > 0) setPlano((p) => ({ ...p, previstos: p.previstos || String(r.itens.length) }));
      })
      .catch((f) => setErro(mensagemDe(f)));
  }, [tipo, id]);

  async function salvar(e: React.FormEvent) {
    e.preventDefault();
    setErro(null);
    if (!nome.trim()) {
      setErro("Informe o nome.");
      return;
    }
    const mudadas = participantes.filter((p) => cotas[p.id] !== undefined && Number(decimal(cotas[p.id]!)) !== Number(p.cota));
    if (mudadas.some((p) => !(Number(decimal(cotas[p.id]!)) > 0))) {
      setErro("Cada cota precisa ser um valor maior que zero.");
      return;
    }
    if (tipo === "waquinha" && (planoInvalido(plano) || faltaConfirmar(plano))) {
      setErro(planoInvalido(plano) ? "Confira o valor prospectado e a cota." : "Confirme os valores ou ajuste a diferença antes de salvar.");
      return;
    }
    setOcupado(true);
    try {
      // As cotas vão primeiro: são as que podem ser recusadas pela regra (abaixo do que já foi pago).
      for (const p of mudadas) await alterarCota(id, p.id, decimal(cotas[p.id]!));
      await editarGrupo(tipo, id, {
        nome: nome.trim(),
        descricao: descricao.trim(),
        imagem: arquivo ? await lerComoBase64(arquivo) : null,
        removerImagem: remover,
        ...(tipo === "waquinha" ? { valorProspectado: valorEmReais(plano.meta)!, cotaPorParticipante: valorEmReais(plano.cota)!, categoria } : {}),
      });
      await aoSalvar();
    } catch (f) {
      setErro(mensagemDe(f));
      setOcupado(false);
    }
  }

  return (
    <form onSubmit={salvar} noValidate>
      <span className="rotulo">Imagem de capa</span>
      <EnvioDeImagem
        rotulo={arquivo ? arquivo.name : dados.temImagem ? "Trocar imagem" : "Escolher imagem"}
        aoRecusar={setErro}
        aoEscolher={(a) => {
          setErro(null);
          setRemover(false);
          setArquivo(a);
        }}
      />
      {(arquivo || dados.temImagem) && (
        <button
          type="button"
          className="secundario"
          onClick={() => {
            if (arquivo) setArquivo(null);
            else setRemover(!remover);
          }}
        >
          <Icone nome={remover ? "arrow-counterclockwise" : "trash"} /> {arquivo ? "Descartar a nova imagem" : remover ? "Manter a imagem atual" : "Remover imagem"}
        </button>
      )}
      {remover && <p className="apoio">A imagem será removida ao salvar.</p>}
      <label htmlFor="g-nome">Nome</label>
      <input id="g-nome" maxLength={80} value={nome} onChange={(e) => setNome(e.target.value)} />
      <label htmlFor="g-descricao">Descrição</label>
      <textarea id="g-descricao" rows={3} maxLength={500} value={descricao} onChange={(e) => setDescricao(e.target.value)} />
      {tipo === "waquinha" && (
        <>
          <SeletorDeCategoria valor={categoria} aoMudar={setCategoria} />
          <p className="apoio">
            {dados.categoria
              ? "Todos os pagamentos desta Waquinha contam nesta categoria. Mudar não altera valores nem o histórico."
              : "Enquanto não houver categoria, cada pagamento antigo conta na própria. Ao escolher uma, todos passam a contar nela."}
          </p>
          <CamposDoPlano id="g" plano={plano} aoMudar={setPlano} />
          <p className="apoio">Mudar a meta ou a cota sugerida não altera as cotas de quem já participa nem os pagamentos.</p>
        </>
      )}
      {participantes.length > 0 && (
        <fieldset>
          <legend>Cotas (R$)</legend>
          {participantes.map((p) => (
            <label key={p.id} className="cota-linha">
              <span>{nomeProprio(p.nome)}</span>
              <input inputMode="decimal" value={cotas[p.id] ?? p.cota.replace(".", ",")} onChange={(e) => setCotas({ ...cotas, [p.id]: e.target.value })} />
            </label>
          ))}
        </fieldset>
      )}
      <p className="apoio">Quem pode registrar pagamentos é definido na criação e não muda.</p>
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      <button className="principal" disabled={ocupado}>
        {ocupado ? "Salvando…" : "Salvar"}
      </button>
      <button type="button" className="secundario" onClick={aoCancelar}>
        Cancelar
      </button>
      <ExcluirGrupo tipo={tipo} id={id} nome={titulo(dados.nome)} />
    </form>
  );
}
