import { useState } from "react";
import { criarUsuario } from "../api";
import { mensagemDe } from "../mensagens";
import { mascararCpf } from "./Cpf";
import { Modal } from "./Modal";

/**
 * Formulário de cadastro de usuário, usado pelo Painel do administrador. Esconder não protege:
 * a API confere a permissão a cada pedido.
 */
export function NovoUsuario({ aoCadastrar, aoFechar }: { aoCadastrar: () => void; aoFechar: () => void }) {
  const [nome, setNome] = useState("");
  const [cpf, setCpf] = useState("");
  const [senha, setSenha] = useState("");
  const [erro, setErro] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);

  async function cadastrar(e: React.FormEvent) {
    e.preventDefault();
    setErro(null);
    setEnviando(true);
    try {
      await criarUsuario({ nome, cpf, senha });
      aoCadastrar();
    } catch (falha) {
      setErro(mensagemDe(falha));
      setEnviando(false);
    }
  }

  return (
    <Modal titulo="Adicionar usuário" aoFechar={aoFechar}>
      <form onSubmit={cadastrar} noValidate>
        <label htmlFor="u-nome">Nome completo</label>
        <input id="u-nome" autoComplete="off" maxLength={120} value={nome} onChange={(e) => setNome(e.target.value)} required />
        <label htmlFor="u-cpf">CPF</label>
        <input id="u-cpf" inputMode="numeric" autoComplete="off" placeholder="000.000.000-00" value={cpf} onChange={(e) => setCpf(mascararCpf(e.target.value))} required />
        <label htmlFor="u-senha">Senha inicial</label>
        <input id="u-senha" type="password" autoComplete="new-password" maxLength={128} value={senha} onChange={(e) => setSenha(e.target.value)} required />
        <p className="apoio">De 8 a 128 caracteres, com ao menos uma letra maiúscula e um caractere especial (como ! @ # $).</p>
        {erro && (
          <p className="erro" role="alert">
            {erro}
          </p>
        )}
        <button className="principal" disabled={enviando || !nome.trim() || !cpf || !senha}>
          {enviando ? "Cadastrando…" : "Cadastrar"}
        </button>
      </form>
    </Modal>
  );
}
