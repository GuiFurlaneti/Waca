import { useEffect, useState } from "react";
import { associarEmail, recursosDeConta } from "../api";
import { mensagemDe } from "../mensagens";
import { CampoDeSenha } from "./Senha";

/**
 * Conta antiga (entra pelo CPF, sem e-mail) associa um e-mail ao acesso. Pede a senha atual; o link vai para o novo
 * endereço e nada muda na conta até ele ser aberto. Só aparece quando a recuperação de senha está ligada.
 */
export function EmailDeAcesso() {
  const [ligado, setLigado] = useState(false);
  const [email, setEmail] = useState("");
  const [senha, setSenha] = useState("");
  const [aviso, setAviso] = useState<string | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);

  useEffect(() => {
    void recursosDeConta().then((r) => setLigado(r.recuperacaoDeSenha));
  }, []);

  if (!ligado) return null;

  async function enviar(e: React.FormEvent) {
    e.preventDefault();
    if (enviando) return;
    setErro(null);
    setAviso(null);
    setEnviando(true);
    try {
      await associarEmail(email.trim(), senha);
      setSenha("");
      setAviso("Se o endereço puder ser usado, enviamos um link para ele. Abra-o e digite sua senha para concluir.");
    } catch (falha) {
      setErro(mensagemDe(falha));
    } finally {
      setEnviando(false);
    }
  }

  return (
    <section className="secao" aria-labelledby="email-de-acesso">
      <h2 id="email-de-acesso">E-mail de acesso</h2>
      <p className="apoio">Associe um e-mail à sua conta para entrar com ele e poder recuperar a senha se esquecer. O CPF continua valendo.</p>
      <form className="cartao" noValidate onSubmit={enviar} aria-busy={enviando}>
        <label htmlFor="ea-email">E-mail</label>
        <input id="ea-email" type="email" autoComplete="email" inputMode="email" autoCapitalize="none" spellCheck={false} maxLength={77} value={email} onChange={(e) => setEmail(e.target.value)} />
        <label htmlFor="ea-senha">Senha atual</label>
        <CampoDeSenha id="ea-senha" valor={senha} aoMudar={setSenha} autoComplete="current-password" />
        {aviso && (
          <p className="dica" role="status">
            {aviso}
          </p>
        )}
        {erro && (
          <p className="erro" role="alert">
            {erro}
          </p>
        )}
        <button className="principal" disabled={enviando || !email.trim() || !senha}>
          {enviando ? "Enviando…" : "Enviar link de confirmação"}
        </button>
      </form>
    </section>
  );
}
