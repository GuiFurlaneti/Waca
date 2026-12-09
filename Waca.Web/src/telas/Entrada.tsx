import { useState } from "react";
import { entrar } from "../api";
import { mascararCpf } from "../componentes/Cpf";
import { Icone } from "../componentes/Icone";
import { instalado } from "../componentes/InstalarApp";
import { mensagemDe } from "../mensagens";

// Só abre uma conversa: não há cadastro público nem entrada automática.
export const PEDIDO_DE_ACESSO = `https://wa.me/5511985570037?text=${encodeURIComponent(
  "Olá! Gostaria de solicitar acesso ao aplicativo Waca. Poderia me orientar sobre como participar do beta fechado?",
)}`;

// Celular ou tablet (o iPad se apresenta como computador, mas tem tela de toque).
const noCelular = () => /Android|iPhone|iPad|iPod|Mobile/i.test(navigator.userAgent) || (/Macintosh/.test(navigator.userAgent) && navigator.maxTouchPoints > 1);

export function Entrada({ aoEntrar, comConvite }: { aoEntrar: () => void; comConvite?: boolean }) {
  const [cpf, setCpf] = useState("");
  const [senha, setSenha] = useState("");
  const [erro, setErro] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [mostrarSenha, setMostrarSenha] = useState(false);
  const [manterConectado, setManterConectado] = useState(instalado);

  async function enviar(e: React.FormEvent) {
    e.preventDefault();
    setErro(null);
    setEnviando(true);
    try {
      await entrar(cpf, senha, manterConectado, instalado() || noCelular());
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
        {comConvite && (
          <p className="dica" role="status">
            Você recebeu um convite. Entre para ver os detalhes: nada do grupo aparece antes disso.
          </p>
        )}
        <p className="apoio">Use o CPF e a senha que o administrador cadastrou para você.</p>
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
        <label className="opcao">
          <input type="checkbox" checked={manterConectado} onChange={(e) => setManterConectado(e.target.checked)} />
          Manter conectado
        </label>
        {erro && (
          <p id="erro" className="erro" role="alert">
            {erro}
          </p>
        )}
        <button className="principal" disabled={enviando || !cpf || !senha}>
          {enviando ? "Entrando…" : "Entrar"}
        </button>
        <a className="pedir-acesso" href={PEDIDO_DE_ACESSO} target="_blank" rel="noopener noreferrer">
          <Icone nome="whatsapp" /> Pedir acesso pelo WhatsApp
        </a>
      </form>
    </main>
  );
}
