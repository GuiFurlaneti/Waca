import { useState } from "react";
import { Icone } from "./Icone";

/** Mesma regra da API (PoliticaDeSenha) para senhas novas. */
export const REGRA_DA_SENHA = "De 8 a 128 caracteres, com ao menos uma letra maiúscula e um caractere especial (como ! @ # $).";

/** Cada requisito conferido no próprio aparelho, só para orientar; quem decide é a API. */
export function requisitosDaSenha(senha: string): { texto: string; ok: boolean }[] {
  return [
    { texto: "De 8 a 128 caracteres", ok: senha.length >= 8 && senha.length <= 128 },
    { texto: "Uma letra maiúscula", ok: /\p{Lu}/u.test(senha) },
    { texto: "Um caractere especial (como ! @ # $)", ok: /[^\p{L}\p{N}\s]/u.test(senha) },
  ];
}

export function senhaCumpreRequisitos(senha: string): boolean {
  return requisitosDaSenha(senha).every((r) => r.ok);
}

/** Lista dos requisitos, marcando os já cumpridos. */
export function RequisitosDaSenha({ id, senha }: { id: string; senha: string }) {
  return (
    <ul id={id} className="requisitos-da-senha" aria-label="Requisitos da senha">
      {requisitosDaSenha(senha).map((r) => (
        <li key={r.texto} className={r.ok ? "ok" : undefined}>
          <span aria-hidden="true">{r.ok ? "✓" : "•"}</span> {r.texto}
          <span className="sr-only">{r.ok ? " (cumprido)" : " (pendente)"}</span>
        </li>
      ))}
    </ul>
  );
}

/** Campo de senha com botão de mostrar/ocultar. Aceita colar e gerenciadores de senha. */
export function CampoDeSenha({
  id,
  valor,
  aoMudar,
  autoComplete,
  descritoPor,
  invalido,
}: {
  id: string;
  valor: string;
  aoMudar: (valor: string) => void;
  autoComplete: "current-password" | "new-password";
  descritoPor?: string;
  invalido?: boolean;
}) {
  const [mostrar, setMostrar] = useState(false);
  return (
    <div className="campo-senha">
      <input
        id={id}
        type={mostrar ? "text" : "password"}
        autoComplete={autoComplete}
        autoCapitalize="none"
        autoCorrect="off"
        spellCheck={false}
        maxLength={128}
        value={valor}
        onChange={(e) => aoMudar(e.target.value)}
        aria-describedby={descritoPor}
        aria-invalid={invalido || undefined}
        required
      />
      <button type="button" aria-label={mostrar ? "Ocultar senha" : "Mostrar senha"} aria-pressed={mostrar} aria-controls={id} onClick={() => setMostrar(!mostrar)}>
        <Icone nome={mostrar ? "eye-slash" : "eye"} />
      </button>
    </div>
  );
}
