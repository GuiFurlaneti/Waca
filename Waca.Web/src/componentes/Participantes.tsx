import { useEffect, useState } from "react";
import { listarParticipantes, type Participante } from "../api";
import { mensagemDe } from "../mensagens";
import { dataCurta, moeda, nomeProprio } from "./Formato";
import { SeloDeAdministrador } from "./GradeDeMembros";

/**
 * Cotas dos participantes ativos, vistas pelo organizador. A alteração fica no modo de edição do grupo (lápis); o
 * histórico de alterações é imutável.
 */
export function Participantes({ vaquinhaId }: { vaquinhaId: string }) {
  const [itens, setItens] = useState<Participante[] | null>(null);
  const [erro, setErro] = useState<string | null>(null);

  useEffect(() => {
    listarParticipantes(vaquinhaId)
      .then((r) => setItens(r.itens))
      .catch((f) => setErro(mensagemDe(f)));
  }, [vaquinhaId]);

  if (erro)
    return (
      <p className="erro" role="alert">
        {erro}
      </p>
    );
  if (itens === null) return <p className="apoio">Carregando…</p>;
  if (itens.length === 0) return <p className="vazio">Ninguém aceitou o convite ainda.</p>;
  return (
    <ul className="lista">
      {itens.map((p) => (
        <li key={p.id} className="item">
          <strong>{nomeProprio(p.nome)}</strong>
          {p.administrador && <SeloDeAdministrador />}
          <span className="apoio">
            {p.email || "Criador"} · desde {dataCurta(p.ativadoEm)}
          </span>
          <span className="valor">{moeda(p.cota)}</span>
        </li>
      ))}
    </ul>
  );
}
