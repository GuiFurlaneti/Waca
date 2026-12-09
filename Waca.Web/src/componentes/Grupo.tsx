import { useEffect, useState } from "react";
import { listarMembros, type Membro } from "../api";
import { mensagemDe } from "../mensagens";
import { ConvidarDaLista } from "./ConviteDoGrupo";
import { GradeDeMembros } from "./GradeDeMembros";
import { FaltaDaCota, SituacaoCurtaDaCota } from "./SituacaoDaCota";

/** Quem faz parte da Waquinha. Chaves PIX, telefone e saída ficam no resumo de cada pessoa. */
export function MembrosDoGrupo({ id, versao, aoMudar }: { id: string; versao: number; aoMudar: () => void }) {
  const [membros, setMembros] = useState<Membro[] | null>(null);
  const [erro, setErro] = useState<string | null>(null);

  useEffect(() => {
    listarMembros(id)
      .then(setMembros)
      .catch((f) => setErro(mensagemDe(f)));
    // `versao` muda a cada pagamento ou cota alterada: a situação de cada pessoa é buscada de novo.
  }, [id, versao]);

  const souOrganizador = membros?.some((m) => m.souEu && m.administrador) ?? false;

  return (
    <section className="secao" aria-labelledby="membros">
      <h2 id="membros">Quem faz parte</h2>
      {erro && <p className="erro">{erro}</p>}
      {membros && (
        <GradeDeMembros
          tipo="waquinha"
          grupoId={id}
          aoMudar={aoMudar}
          membros={membros.map((m) => ({ ...m, indicador: m.falta !== null ? <FaltaDaCota falta={m.falta} /> : m.cota && <SituacaoCurtaDaCota cota={m.cota} />, podeSair: !m.organizador && (m.souEu || souOrganizador) }))}
        />
      )}
      {membros && souOrganizador && <ConvidarDaLista tipo="waquinha" id={id} sozinho={membros.length === 1} />}
    </section>
  );
}
