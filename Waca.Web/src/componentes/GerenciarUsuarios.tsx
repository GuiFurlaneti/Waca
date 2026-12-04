import { useState } from "react";
import { criarUsuario } from "../api";
import { mensagemDe } from "../mensagens";
import { mascararCpf } from "./Cpf";
import { Modal } from "./Modal";

/** Seção administrativa do perfil. Esconder não protege: a API confere a permissão a cada pedido. */
export function GerenciarUsuarios() {
  const [aberto, setAberto] = useState(false);
  const [nome, setNome] = useState("");
  const [cpf, setCpf] = useState("");
  const [senha, setSenha] = useState("");
  const [erro, setErro] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);

  function fechar() {
    setAberto(false);
    setNome("");
    setCpf("");
    setSenha("");
    setErro(null);
  }

  async function cadastrar(e: React.FormEvent) {
    e.preventDefault();
    setErro(null);
    setEnviando(true);
    try {
      await criarUsuario({ nome, cpf, senha });
      fechar();
      setAviso("Usuário cadastrado com sucesso!");
    } catch (falha) {
      setErro(mensagemDe(falha));
    } finally {
      setEnviando(false);
    }
  }

  return (
    <section className="secao" aria-labelledby="administracao">
      <h2 id="administracao">Gerenciamento administrativo</h2>
      <p className="apoio">Gerenciar usuários</p>
      {aviso && (
        <p className="dica" role="status">
          {aviso}
        </p>
      )}
      <div className="acoes">
        <button
          type="button"
          className="secundario"
          onClick={() => {
            setAviso(null);
            setAberto(true);
          }}
        >
          Adicionar novo usuário
        </button>
      </div>
      {aberto && (
        <Modal titulo="Adicionar novo usuário" aoFechar={fechar}>
          <form onSubmit={cadastrar} noValidate>
            <label htmlFor="u-nome">Nome completo</label>
            <input id="u-nome" autoComplete="off" maxLength={120} value={nome} onChange={(e) => setNome(e.target.value)} required />
            <label htmlFor="u-cpf">CPF</label>
            <input id="u-cpf" inputMode="numeric" autoComplete="off" placeholder="000.000.000-00" value={cpf} onChange={(e) => setCpf(mascararCpf(e.target.value))} required />
            <label htmlFor="u-senha">Senha inicial</label>
            <input id="u-senha" type="password" autoComplete="new-password" maxLength={128} value={senha} onChange={(e) => setSenha(e.target.value)} required />
            <p className="apoio">Mínimo de 8 caracteres.</p>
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
      )}
    </section>
  );
}
