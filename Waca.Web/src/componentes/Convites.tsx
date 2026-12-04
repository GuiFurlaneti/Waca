import { Icone } from "./Icone";
import { useEffect, useState } from "react";
import { ErroDaApi, emitirConvite, listarConvites, revogarConvite, type Convite, type EstadoDoConvite } from "../api";
import { mensagemDe } from "../mensagens";

import { dataCurta as data, moeda } from "./Formato";

/** Estado por ícone e texto, nunca só por cor. */
const ROTULOS: Record<EstadoDoConvite, { icone: string; texto: string }> = {
  pendente: { icone: "hourglass-split", texto: "Pendente" },
  expirado: { icone: "hourglass-bottom", texto: "Expirado" },
  revogado: { icone: "slash-circle", texto: "Cancelado" },
  aceito: { icone: "check-circle", texto: "Aceito" },
  recusado: { icone: "x-circle", texto: "Recusado" },
};

/** Aceita vírgula decimal ("120,50"); o restante é validado pela API. */
const normalizarCota = (texto: string) => {
  const limpo = texto.replace(/^R\$\s*/i, "").trim();
  return limpo.includes(".") ? limpo : limpo.replace(",", ".");
};

type Campos = { nome: string; email: string; cota: string };
const VAZIO: Campos = { nome: "", email: "", cota: "" };

export function Convites({ vaquinhaId, cotaPadrao = "" }: { vaquinhaId: string; cotaPadrao?: string }) {
  const [itens, setItens] = useState<Convite[] | null>(null);
  const [erroDaLista, setErroDaLista] = useState<string | null>(null);
  const [campos, setCampos] = useState<Campos>({ ...VAZIO, cota: cotaPadrao });
  const [erro, setErro] = useState<{ texto: string; campo: string | null } | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [confirmando, setConfirmando] = useState<string | null>(null);
  const [aviso, setAviso] = useState<Convite | null>(null);
  const [erroDaAcao, setErroDaAcao] = useState<string | null>(null);

  async function carregar() {
    try {
      setErroDaLista(null);
      setItens(await listarConvites(vaquinhaId));
    } catch (falha) {
      setErroDaLista(mensagemDe(falha));
    }
  }

  useEffect(() => {
    void carregar();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [vaquinhaId]);

  async function convidar(e: React.FormEvent) {
    e.preventDefault();
    setErro(null);
    setEnviando(true);
    try {
      const novo = await emitirConvite(vaquinhaId, {
        nome: campos.nome.trim(),
        email: campos.email.trim(),
        cota: normalizarCota(campos.cota),
      });
      setItens((atuais) => [novo, ...(atuais ?? [])]);
      setAviso(novo);
      setCampos({ ...VAZIO, cota: cotaPadrao });
    } catch (falha) {
      setErro({ texto: mensagemDe(falha), campo: falha instanceof ErroDaApi ? falha.campo : null });
    } finally {
      setEnviando(false);
    }
  }

  async function revogar(id: string) {
    setErroDaAcao(null);
    try {
      await revogarConvite(vaquinhaId, id);
      setErro(null);
      setConfirmando(null);
      await carregar();
    } catch (falha) {
      setErroDaAcao(mensagemDe(falha));
      setConfirmando(null);
      await carregar();
    }
  }

  const invalido = (campo: string) => (erro?.campo === campo ? true : undefined);
  const mensagemId = erro ? "erro-convite" : undefined;

  return (
    <section className="secao" aria-labelledby="convites">
      <h2 id="convites">Convites</h2>
      <p className="apoio">
        Cada pessoa recebe um convite individual com a cota combinada. Convite pendente ainda não entra no total combinado.
      </p>

      <form onSubmit={convidar} className="cartao" noValidate>
        <label htmlFor="convite-nome">Nome</label>
        <input
          id="convite-nome"
          value={campos.nome}
          maxLength={80}
          autoComplete="off"
          onChange={(e) => setCampos({ ...campos, nome: e.target.value })}
          aria-invalid={invalido("nome")}
          aria-describedby={invalido("nome") ? mensagemId : undefined}
        />
        <label htmlFor="convite-email">E-mail</label>
        <input
          id="convite-email"
          type="email"
          inputMode="email"
          autoComplete="off"
          value={campos.email}
          onChange={(e) => setCampos({ ...campos, email: e.target.value })}
          aria-invalid={invalido("email")}
          aria-describedby={invalido("email") ? mensagemId : undefined}
        />
        <label htmlFor="convite-cota">Cota (R$)</label>
        <input
          id="convite-cota"
          inputMode="decimal"
          autoComplete="off"
          placeholder="Ex.: 120,00"
          value={campos.cota}
          onChange={(e) => setCampos({ ...campos, cota: e.target.value })}
          aria-invalid={invalido("cota")}
          aria-describedby={invalido("cota") ? mensagemId : undefined}
        />
        {erro && (
          <p id="erro-convite" className="erro" role="alert">
            {erro.texto}
          </p>
        )}
        <button className="principal" disabled={enviando || !campos.nome.trim() || !campos.email.trim() || !campos.cota.trim()}>
          {enviando ? "Enviando…" : "Convidar"}
        </button>
      </form>

      {aviso && (
        <p className="dica" role="status">
          Convite criado para <strong>{aviso.nome}</strong>. Avise a pessoa: ela deve abrir o Waca e entrar com o e-mail{" "}
          <strong>{aviso.email}</strong>; o convite aparecerá para ela, que poderá aceitar ou recusar.{" "}
          <button type="button" className="secundario" onClick={() => void navigator.clipboard.writeText(`${window.location.origin}/#/`)}>
            Copiar link do app
          </button>
        </p>
      )}

      {erroDaAcao && (
        <p className="erro" role="alert">
          {erroDaAcao}
        </p>
      )}

      {erroDaLista ? (
        <div role="alert">
          <p className="erro">{erroDaLista}</p>
          <button className="secundario" onClick={() => void carregar()}>
            Tentar de novo
          </button>
        </div>
      ) : itens === null ? (
        <p className="apoio" aria-busy="true">
          Carregando convites…
        </p>
      ) : itens.length === 0 ? (
        <p className="vazio">Nenhum convite ainda. Convide a primeira pessoa acima.</p>
      ) : (
        <ul className="lista">
          {itens.map((c) => (
            <li key={c.id} className="item convite">
              <div className="convite-topo">
                <strong>{c.nome}</strong>
                <span className={`etiqueta ${c.estado}`}>
                  <Icone nome={ROTULOS[c.estado].icone} /> {ROTULOS[c.estado].texto}
                </span>
              </div>
              <span className="apoio">{c.email}</span>
              <span className="valor">{moeda(c.cota)}</span>
              {c.estado === "pendente" && (
                <span className="apoio">Válido até {data(c.expiraEm)}</span>
              )}
              {c.estado === "pendente" &&
                (confirmando === c.id ? (
                  <div className="acoes" role="group" aria-label={`Cancelar convite de ${c.nome}`}>
                    <button className="secundario" onClick={() => void revogar(c.id)}>
                      Confirmar cancelamento
                    </button>
                    <button className="secundario" onClick={() => setConfirmando(null)}>
                      Cancelar
                    </button>
                  </div>
                ) : (
                  <div className="acoes">
                    <button className="secundario" onClick={() => setConfirmando(c.id)}>
                      Cancelar convite
                    </button>
                  </div>
                ))}
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
