import { useState } from "react";
import { entrar } from "../api";
import { mascararCpf } from "../componentes/Cpf";
import { mensagemDe } from "../mensagens";

export function Entrada({ aoEntrar }: { aoEntrar: () => void }) {
  const [cpf, setCpf] = useState("");
  const [senha, setSenha] = useState("");
  const [erro, setErro] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);

  async function enviar(e: React.FormEvent) {
    e.preventDefault();
    setErro(null);
    setEnviando(true);
    try {
      await entrar(cpf, senha);
      aoEntrar();
    } catch (falha) {
      setErro(mensagemDe(falha));
      setEnviando(false);
    }
  }

  return (
    <main className="pagina estreita">
      <img className="logo" src="/waca-horizontal-preta.svg" alt="Waca" />
      <form onSubmit={enviar} noValidate>
        <h1>Entrar</h1>
        <p className="apoio">Fase de testes: o acesso é criado pelo administrador.</p>
        <label htmlFor="cpf">CPF</label>
        <input
          id="cpf"
          autoComplete="username"
          placeholder="000.000.000-00"
          value={cpf}
          onChange={(e) => setCpf(/^\s*[a-z]/i.test(e.target.value) ? e.target.value : mascararCpf(e.target.value))}
          aria-invalid={erro ? true : undefined}
          aria-describedby={erro ? "erro" : undefined}
          required
        />
        <label htmlFor="senha">Senha</label>
        <input id="senha" type="password" autoComplete="current-password" maxLength={128} value={senha} onChange={(e) => setSenha(e.target.value)} required />
        {erro && (
          <p id="erro" className="erro" role="alert">
            {erro}
          </p>
        )}
        <button className="principal" disabled={enviando || !cpf || !senha}>
          {enviando ? "Entrando…" : "Entrar"}
        </button>
      </form>
    </main>
  );
}
