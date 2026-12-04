import { useEffect, useState } from "react";
import { listarMembros, type Membro } from "../api";
import { mensagemDe } from "../mensagens";
import { GradeDeMembros } from "./GradeDeMembros";

/** Quem faz parte da Waquinha. Chaves PIX, telefone e saída ficam no resumo de cada pessoa. */
export function MembrosDoGrupo({ id, aoMudar }: { id: string; aoMudar: () => void }) {
  const [membros, setMembros] = useState<Membro[] | null>(null);
  const [erro, setErro] = useState<string | null>(null);

  useEffect(() => {
    listarMembros(id)
      .then(setMembros)
      .catch((f) => setErro(mensagemDe(f)));
  }, [id]);

  const souOrganizador = membros?.some((m) => m.souEu && m.organizador) ?? false;

  return (
    <section className="secao" aria-labelledby="membros">
      <h2 id="membros">Quem faz parte</h2>
      {erro && <p className="erro">{erro}</p>}
      {membros && (
        <GradeDeMembros
          tipo="waquinha"
          grupoId={id}
          aoMudar={aoMudar}
          membros={membros.map((m) => ({ ...m, podeSair: !m.organizador && (m.souEu || souOrganizador) }))}
        />
      )}
    </section>
  );
}
