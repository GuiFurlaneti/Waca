import { Icone } from "./Icone";
import { useEffect, useRef, useState } from "react";
import { mensagemDe } from "../mensagens";

export interface DadosDoGrupo {
  nome: string;
  descricao: string;
  somenteCriadorRegistra: boolean;
}

const PERMISSOES = [
  { somente: false, icone: "people", titulo: "Todos os participantes", texto: "Cada pessoa registra os próprios pagamentos. Você pode corrigir qualquer um." },
  { somente: true, icone: "person", titulo: "Somente o criador", texto: "Só você registra, edita e exclui os pagamentos." },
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
  children,
}: {
  aberto: boolean;
  titulo: string;
  exemplo: string;
  confirmar: string;
  aoFechar: () => void;
  aoCriar: (dados: DadosDoGrupo) => Promise<void>;
  /** Impede confirmar enquanto os campos específicos não estiverem prontos. */
  bloqueado?: boolean;
  children?: React.ReactNode;
}) {
  const dialogo = useRef<HTMLDialogElement>(null);
  const [dados, setDados] = useState<DadosDoGrupo>({ nome: "", descricao: "", somenteCriadorRegistra: false });
  const [erro, setErro] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);

  useEffect(() => {
    if (aberto && !dialogo.current?.open) dialogo.current?.showModal();
    if (!aberto) dialogo.current?.close();
  }, [aberto]);

  async function enviar(e: React.FormEvent) {
    e.preventDefault();
    setErro(null);
    setEnviando(true);
    try {
      await aoCriar({ ...dados, nome: dados.nome.trim(), descricao: dados.descricao.trim() });
      setDados({ nome: "", descricao: "", somenteCriadorRegistra: false });
      aoFechar();
    } catch (falha) {
      setErro(mensagemDe(falha));
    } finally {
      setEnviando(false);
    }
  }

  return (
    <dialog ref={dialogo} className="modal" onClose={aoFechar} aria-label={titulo}>
      <div className="modal-topo">
        <h2>{titulo}</h2>
        <button type="button" className="fechar" onClick={aoFechar} aria-label="Fechar">
          <Icone nome="x-lg" />
        </button>
      </div>
      <form onSubmit={enviar} noValidate>
        <label htmlFor={`${titulo}-nome`}>Nome</label>
        <input id={`${titulo}-nome`} value={dados.nome} maxLength={80} placeholder={exemplo} onChange={(e) => setDados({ ...dados, nome: e.target.value })} />
        <label htmlFor={`${titulo}-descricao`}>Descrição (opcional)</label>
        <textarea id={`${titulo}-descricao`} value={dados.descricao} maxLength={500} rows={2} onChange={(e) => setDados({ ...dados, descricao: e.target.value })} />
        {children}
        <fieldset>
          <legend>Quem pode registrar pagamentos?</legend>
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
          <p className="apoio">Não há aprovação: o pagamento vale na hora. Essa escolha não muda depois.</p>
        </fieldset>
        {erro && (
          <p className="erro" role="alert">
            {erro}
          </p>
        )}
        <button className="principal" disabled={enviando || bloqueado || !dados.nome.trim()}>
          {enviando ? "Criando…" : confirmar}
        </button>
        <button type="button" className="secundario" onClick={aoFechar}>
          Cancelar
        </button>
      </form>
    </dialog>
  );
}
