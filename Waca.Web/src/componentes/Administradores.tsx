import { useEffect, useState } from "react";
import { definirAdministradores, obterSituacao, type SituacaoDoGrupo, type TipoDeGrupo } from "../api";
import { mensagemDe } from "../mensagens";
import { nomeProprio } from "./Formato";

/**
 * Quem administra o grupo. O criador fica sempre marcado, então o grupo nunca fica sem administrador. Tem botão próprio:
 * não é gravado junto com o restante da edição. A permissão é conferida no servidor.
 */
export function Administradores({ tipo, id, aoSalvar }: { tipo: TipoDeGrupo; id: string; aoSalvar: (continuoAdministrando: boolean) => void }) {
  const [membros, setMembros] = useState<SituacaoDoGrupo["membros"] | null>(null);
  const [marcados, setMarcados] = useState<string[]>([]);
  const [erro, setErro] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);

  useEffect(() => {
    obterSituacao(tipo, id)
      .then((s) => {
        setMembros(s.membros);
        setMarcados(s.membros.filter((m) => m.administrador && !m.criador).map((m) => m.pessoaId));
      })
      .catch((f) => setErro(mensagemDe(f)));
  }, [tipo, id]);

  const mudou = membros?.some((m) => !m.criador && m.administrador !== marcados.includes(m.pessoaId)) ?? false;

  async function salvar() {
    setErro(null);
    setOcupado(true);
    try {
      await definirAdministradores(tipo, id, marcados);
      aoSalvar(!!membros?.some((m) => m.souEu && (m.criador || marcados.includes(m.pessoaId))));
    } catch (f) {
      setErro(mensagemDe(f));
      setOcupado(false);
    }
  }

  return (
    <fieldset>
      <legend>Administradores</legend>
      <p className="apoio">Administradores editam o grupo, convidam, removem pessoas e cuidam dos pagamentos. Só o criador pode excluir o grupo.</p>
      {!membros && !erro && <p className="apoio">Carregando…</p>}
      {membros?.map((m) => (
        <label key={m.pessoaId} className="opcao administrador">
          <input
            type="checkbox"
            disabled={m.criador}
            checked={m.criador || marcados.includes(m.pessoaId)}
            onChange={(e) => setMarcados(e.target.checked ? [...marcados, m.pessoaId] : marcados.filter((p) => p !== m.pessoaId))}
          />
          <span>
            {nomeProprio(m.nome)}
            {m.souEu ? " (você)" : ""}
          </span>
          {(m.criador || m.administrador) && <span className="selo-situacao quitado">{m.criador ? "Criador" : "Administrador"}</span>}
        </label>
      ))}
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      <button type="button" className="secundario" disabled={ocupado || !mudou} onClick={() => void salvar()}>
        {ocupado ? "Salvando…" : "Salvar administradores"}
      </button>
    </fieldset>
  );
}
