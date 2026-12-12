import { useEffect, useState } from "react";
import { entrar, ErroDaApi, recursosDeConta, type RecursosDeConta } from "../api";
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

/** E-mail que a tela "Só falta confirmar seu e-mail" mostra e usa no reenvio; só em memória, nesta aba. */
export const emailDoCadastro = { valor: "" };

export function Entrada({ aoEntrar, comConvite }: { aoEntrar: () => void; comConvite?: boolean }) {
  const [cpf, setCpf] = useState("");
  const [recursos, setRecursos] = useState<RecursosDeConta>({ cadastroPublico: false, recuperacaoDeSenha: false });
  const [naoConfirmado, setNaoConfirmado] = useState(false);
  useEffect(() => {
    void recursosDeConta().then(setRecursos);
  }, []);
  const [senha, setSenha] = useState("");
  const [erro, setErro] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [mostrarSenha, setMostrarSenha] = useState(false);
  const [manterConectado, setManterConectado] = useState(instalado);

  async function enviar(e: React.FormEvent) {
    e.preventDefault();
    setErro(null);
    setNaoConfirmado(false);
    setEnviando(true);
    try {
      await entrar(cpf, senha, manterConectado, instalado() || noCelular());
      aoEntrar();
    } catch (falha) {
      setNaoConfirmado(falha instanceof ErroDaApi && falha.codigo === "email_nao_confirmado");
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
        <label htmlFor="cpf">E-mail</label>
        <input
          id="cpf"
          autoComplete="username"
          inputMode="email"
          autoCapitalize="none"
          autoCorrect="off"
          spellCheck={false}
          placeholder="voce@exemplo.com"
          value={cpf}
          // Só dígitos e pontuação de CPF ganham a máscara; e-mail e o login "admin" ficam como digitados.
          onChange={(e) => setCpf(/^[\d.\-\s]+$/.test(e.target.value) ? mascararCpf(e.target.value) : e.target.value)}
          aria-invalid={erro ? true : undefined}
          aria-describedby={erro ? "erro dica-cpf" : "dica-cpf"}
          required
        />
        <p id="dica-cpf" className="apoio pequena">Conta antiga, sem e-mail? Use seu CPF neste campo.</p>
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
        {naoConfirmado && recursos.cadastroPublico && (
          <a
            className="link-da-entrada"
            href="#/confirme-seu-email"
            onClick={() => {
              emailDoCadastro.valor = cpf.includes("@") ? cpf.trim() : "";
            }}
          >
            Reenviar o e-mail de confirmação
          </a>
        )}
        <button className="principal" disabled={enviando || !cpf || !senha}>
          {enviando ? "Entrando…" : "Entrar"}
        </button>
        {recursos.recuperacaoDeSenha && (
          <a className="link-da-entrada" href="#/esqueci-minha-senha">
            Esqueci minha senha
          </a>
        )}
        {recursos.cadastroPublico ? (
          <p className="criar-conta-chamada">
            Ainda não tem conta? <a href="#/criar-conta">Criar conta</a>
          </p>
        ) : (
          <a className="pedir-acesso" href={PEDIDO_DE_ACESSO} target="_blank" rel="noopener noreferrer">
            <Icone nome="whatsapp" /> Pedir acesso pelo WhatsApp
          </a>
        )}
      </form>
    </main>
  );
}
