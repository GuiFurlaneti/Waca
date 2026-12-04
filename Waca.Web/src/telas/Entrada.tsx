import { useState } from "react";
import { entrar } from "../api";
import { mascararCpf } from "../componentes/Cpf";
import { Icone } from "../componentes/Icone";
import { mensagemDe } from "../mensagens";

// Só abre uma conversa: não há cadastro público nem entrada automática.
const PEDIDO_DE_ACESSO = `https://wa.me/5511985570037?text=${encodeURIComponent(
  "Olá! Gostaria de solicitar acesso ao aplicativo Waquinhas e Rats. Poderia me orientar sobre como participar do beta fechado?",
)}`;

export function Entrada({ aoEntrar }: { aoEntrar: () => void }) {
  const [cpf, setCpf] = useState("");
  const [senha, setSenha] = useState("");
  const [erro, setErro] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [mostrarSenha, setMostrarSenha] = useState(false);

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
    <main className="pagina estreita entrada">
      <img className="logo" src="/waca-horizontal-preta.svg" alt="Waca" />
      <form onSubmit={enviar} noValidate aria-busy={enviando}>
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
        <div className="campo-senha">
          <input id="senha" type={mostrarSenha ? "text" : "password"} autoComplete="current-password" autoCapitalize="none" autoCorrect="off" spellCheck={false} maxLength={128} value={senha} onChange={(e) => setSenha(e.target.value)} required />
          <button type="button" aria-label={mostrarSenha ? "Ocultar senha" : "Mostrar senha"} aria-pressed={mostrarSenha} aria-controls="senha" onClick={() => setMostrarSenha(!mostrarSenha)}>
            <Icone nome={mostrarSenha ? "eye-slash" : "eye"} />
          </button>
        </div>
        {erro && (
          <p id="erro" className="erro" role="alert">
            {erro}
          </p>
        )}
        <button className="principal" disabled={enviando || !cpf || !senha}>
          {enviando ? "Entrando…" : "Entrar"}
        </button>
        <a className="pedir-acesso" href={PEDIDO_DE_ACESSO} target="_blank" rel="noopener noreferrer">
          <Icone nome="whatsapp" /> Solicitar acesso ao administrador
        </a>
      </form>
    </main>
  );
}
