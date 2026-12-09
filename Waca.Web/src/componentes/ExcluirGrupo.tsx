import { useEffect, useState } from "react";
import { excluirGrupo, obterRats, obterSituacao, type TipoDeGrupo } from "../api";
import { mensagemDe } from "../mensagens";
import { Icone } from "./Icone";
import { Modal } from "./Modal";

/** Ação discreta, no fim da edição (que só o criador abre). O servidor confere a permissão de novo. */
export function ExcluirGrupo({ tipo, id, nome }: { tipo: TipoDeGrupo; id: string; nome: string }) {
  const [aberto, setAberto] = useState(false);
  return (
    <>
      <button type="button" className="excluir-grupo" onClick={() => setAberto(true)}>
        <Icone nome="trash" /> Excluir {tipo === "rats" ? "Rateio" : "Vaquinha"}
      </button>
      {aberto && (
        <Modal titulo={`Excluir ${nome}?`} aoFechar={() => setAberto(false)}>
          <Confirmacao tipo={tipo} id={id} nome={nome} aoCancelar={() => setAberto(false)} />
        </Modal>
      )}
    </>
  );
}

function Confirmacao({ tipo, id, nome, aoCancelar }: { tipo: TipoDeGrupo; id: string; nome: string; aoCancelar: () => void }) {
  const [emAberto, setEmAberto] = useState<string[] | null>(null);
  const [ciente, setCiente] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);

  // Pendências não impedem a exclusão, mas precisam ficar visíveis antes de confirmar.
  useEffect(() => {
    Promise.all([obterSituacao(tipo, id), tipo === "rats" ? obterRats(id) : Promise.resolve(null)])
      .then(([situacao, rats]) => {
        const avisos: string[] = [];
        const pendencias = situacao.pendencias.filter((p) => !p.decisao).length;
        if (pendencias > 0) avisos.push(pendencias === 1 ? "1 pendência em aberto" : `${pendencias} pendências em aberto`);
        const comSaldo = rats?.membros.filter((m) => Number(m.saldo) !== 0).length ?? 0;
        if (comSaldo > 0) avisos.push(`${comSaldo} participantes com saldo a acertar`);
        setEmAberto(avisos);
      })
      .catch((f) => setErro(mensagemDe(f)));
  }, [tipo, id]);

  async function excluir() {
    setErro(null);
    setOcupado(true);
    try {
      await excluirGrupo(tipo, id);
      window.sessionStorage.setItem("waca:aviso", `“${nome}” foi excluído.`);
      window.location.hash = "#/waquinhas";
    } catch (f) {
      setErro(mensagemDe(f));
      setOcupado(false);
    }
  }

  return (
    <>
      <p>
        <strong>{nome}</strong> deixa de aparecer para todos os participantes e os links de convite param de funcionar. Não há como desfazer pelo app.
      </p>
      <p className="apoio">
        Os registros financeiros e a auditoria são preservados.
        {tipo === "waquinha" ? " Cotas ainda não pagas deixam de ser cobradas aqui." : " Saldos não acertados deixam de aparecer aqui."}
      </p>
      {emAberto && emAberto.length > 0 && (
        <p className="erro" role="alert">
          Ainda há: {emAberto.join(" e ")}.
        </p>
      )}
      <label className="confirmacao">
        <input type="checkbox" checked={ciente} onChange={(e) => setCiente(e.target.checked)} /> Entendo as consequências e quero excluir.
      </label>
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      <button type="button" className="perigo" disabled={!ciente || ocupado || emAberto === null} onClick={() => void excluir()}>
        {ocupado ? "Excluindo…" : "Excluir definitivamente da lista"}
      </button>
      <button type="button" className="secundario" onClick={aoCancelar}>
        Cancelar
      </button>
    </>
  );
}
