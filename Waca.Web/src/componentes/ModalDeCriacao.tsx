import { Icone } from "./Icone";
import { useEffect, useRef, useState } from "react";
import { mensagemDe } from "../mensagens";
import { Revisao } from "./Revisao";

export interface DadosDoGrupo {
  nome: string;
  descricao: string;
  somenteCriadorRegistra: boolean;
}

const PERMISSOES = [
  { somente: false, icone: "people", titulo: "Todos os participantes", texto: "Cada pessoa registra os próprios pagamentos. Você pode corrigir qualquer um." },
  { somente: true, icone: "person", titulo: "Somente administradores", texto: "Só você e quem você nomear administrador registram, editam e excluem os pagamentos." },
];

/** Modal de criação compartilhado por Waquinha e Rats; `children` recebe os campos específicos. */
export function ModalDeCriacao({
  aberto,
  titulo,
  exemplo,
  confirmar,
  aoFechar,
  aoCriar,
  bloqueado,
  resumo = [],
  children,
  opcionais,
  notaDaPermissao,
}: {
  aberto: boolean;
  titulo: string;
  exemplo: string;
  confirmar: string;
  aoFechar: () => void;
  aoCriar: (dados: DadosDoGrupo) => Promise<void>;
  /** Impede confirmar enquanto os campos específicos não estiverem prontos. */
  bloqueado?: boolean;
  /** Linhas dos campos específicos na revisão. */
  resumo?: [string, string][];
  children?: React.ReactNode;
  /** Campos específicos que podem ficar em branco; entram em "Detalhes opcionais", junto da descrição. */
  opcionais?: React.ReactNode;
  /** Esclarece o que se registra neste modo. */
  notaDaPermissao?: string;
}) {
  const dialogo = useRef<HTMLDialogElement>(null);
  const [dados, setDados] = useState<DadosDoGrupo>({ nome: "", descricao: "", somenteCriadorRegistra: false });
  const [erro, setErro] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [revisando, setRevisando] = useState(false);
  /** "Nova Waquinha" e "Novo Rats" viram "Revisar Waquinha" e "Revisar Rats". */
  const visivel = revisando ? `Revisar ${titulo.split(" ").slice(1).join(" ")}` : titulo;
  const fechar = () => {
    setRevisando(false);
    setErro(null);
    aoFechar();
  };

  useEffect(() => {
    if (aberto && !dialogo.current?.open) dialogo.current?.showModal();
    if (!aberto) dialogo.current?.close();
  }, [aberto]);

  async function criar() {
    setErro(null);
    setEnviando(true);
    try {
      await aoCriar({ ...dados, nome: dados.nome.trim(), descricao: dados.descricao.trim() });
      setDados({ nome: "", descricao: "", somenteCriadorRegistra: false });
      fechar();
    } catch (falha) {
      setErro(mensagemDe(falha));
    } finally {
      setEnviando(false);
    }
  }

  return (
    <dialog ref={dialogo} className="modal" onClose={fechar} aria-label={visivel}>
      <div className="modal-topo">
        <h2>{visivel}</h2>
        <button type="button" className="fechar" onClick={fechar} aria-label="Fechar">
          <Icone nome="x-lg" />
        </button>
      </div>
      {revisando && (
        <Revisao
          linhas={[
            ["Nome", dados.nome.trim()],
            ...(dados.descricao.trim() ? ([["Descrição", dados.descricao.trim()]] as [string, string][]) : []),
            ...resumo,
            ["Registra pagamentos", PERMISSOES.find((p) => p.somente === dados.somenteCriadorRegistra)!.titulo],
          ]}
          nota="Ao confirmar, o grupo é criado e você pode convidar as pessoas. Nenhum dinheiro é transferido."
          confirmar={confirmar}
          ocupado={enviando}
          erro={erro}
          aoConfirmar={() => void criar()}
          aoVoltar={() => {
            setErro(null);
            setRevisando(false);
          }}
        />
      )}
      <form
        hidden={revisando}
        noValidate
        onSubmit={(e) => {
          e.preventDefault();
          setErro(null);
          setRevisando(true);
        }}
      >
        <label htmlFor={`${titulo}-nome`}>Nome</label>
        <input id={`${titulo}-nome`} value={dados.nome} maxLength={80} placeholder={exemplo} onChange={(e) => setDados({ ...dados, nome: e.target.value })} />
        {children}
        <fieldset>
          <legend>Quem pode registrar pagamentos?</legend>
          <p className="apoio">
            {notaDaPermissao && `${notaDaPermissao} `}Não há aprovação: o registro vale na hora. Essa escolha não muda depois.
          </p>
          {PERMISSOES.map((p) => (
            <label key={p.titulo} className={dados.somenteCriadorRegistra === p.somente ? "escolha marcada" : "escolha"}>
              <input
                type="radio"
                name={`${titulo}-permissao`}
                checked={dados.somenteCriadorRegistra === p.somente}
                onChange={() => setDados({ ...dados, somenteCriadorRegistra: p.somente })}
              />
              <span aria-hidden="true"><Icone nome={p.icone} /></span>
              <span>
                <strong>{p.titulo}</strong>
                <small>{p.texto}</small>
              </span>
            </label>
          ))}
        </fieldset>
        <details className="opcionais">
          <summary>Detalhes opcionais</summary>
          <label htmlFor={`${titulo}-descricao`}>Descrição (opcional)</label>
          <textarea id={`${titulo}-descricao`} value={dados.descricao} maxLength={500} rows={2} onChange={(e) => setDados({ ...dados, descricao: e.target.value })} />
          {opcionais}
        </details>
        {erro && (
          <p className="erro" role="alert">
            {erro}
          </p>
        )}
        <button className="principal" disabled={bloqueado || !dados.nome.trim()}>
          Revisar {titulo.split(" ").slice(1).join(" ")}
        </button>
        <button type="button" className="secundario" onClick={fechar}>
          Cancelar
        </button>
      </form>
    </dialog>
  );
}
