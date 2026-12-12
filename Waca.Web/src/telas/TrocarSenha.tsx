import { useState } from "react";
import { sair, trocarSenha } from "../api";
import { mensagemDe } from "../mensagens";

/** Primeiro acesso com senha temporária. A API recusa qualquer outra ação até a troca. */
export function TrocarSenha({ aoTrocar, aoSair }: { aoTrocar: () => void; aoSair: () => void }) {
  const [atual, setAtual] = useState("");
  const [nova, setNova] = useState("");
  const [repetida, setRepetida] = useState("");
  const [erro, setErro] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);

  async function enviar(e: React.FormEvent) {
    e.preventDefault();
    if (nova !== repetida) return setErro("A repetição é diferente da nova senha.");
    setErro(null);
    setEnviando(true);
    try {
      await trocarSenha(atual, nova);
      aoTrocar();
    } catch (falha) {
      setErro(mensagemDe(falha));
      setEnviando(false);
    }
  }

  return (
    <main className="pagina estreita">
      <img className="logo" src="/waca-horizontal-preta.svg" alt="Waca" />
      <form onSubmit={enviar} noValidate>
        <h1>Crie sua senha</h1>
        <p className="apoio">A senha atual é temporária. Troque-a para continuar.</p>
        <label htmlFor="s-atual">Senha atual</label>
        <input id="s-atual" type="password" autoComplete="current-password" maxLength={128} value={atual} onChange={(e) => setAtual(e.target.value)} required />
        <label htmlFor="s-nova">Nova senha</label>
        <input id="s-nova" type="password" autoComplete="new-password" maxLength={128} value={nova} onChange={(e) => setNova(e.target.value)} required />
        <label htmlFor="s-repetida">Repita a nova senha</label>
        <input id="s-repetida" type="password" autoComplete="new-password" maxLength={128} value={repetida} onChange={(e) => setRepetida(e.target.value)} required />
        <p className="apoio">De 8 a 128 caracteres, com ao menos uma letra maiúscula e um caractere especial (como ! @ # $).</p>
        {erro && (
          <p className="erro" role="alert">
            {erro}
          </p>
        )}
        <button className="principal" disabled={enviando || !atual || !nova || !repetida}>
          {enviando ? "Salvando…" : "Trocar senha"}
        </button>
      </form>
      <div className="acoes">
        <button type="button" className="secundario" onClick={() => void sair().finally(aoSair)}>
          Sair
        </button>
      </div>
    </main>
  );
}
