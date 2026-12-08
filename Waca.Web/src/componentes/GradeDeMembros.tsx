import { useEffect, useState } from "react";
import { obterPerfilDoMembro, urlDaFotoDoMembro, urlDaFotoNoRats, type PerfilDoMembro, type TipoDeGrupo } from "../api";
import { mensagemDe } from "../mensagens";
import { moeda, nomeProprio, tempoDesde, titulo } from "./Formato";
import { Icone, IconeDoTipo } from "./Icone";
import { Modal } from "./Modal";
import { BotaoDeSaida } from "./Pendencias";

export interface MembroNaGrade {
  pessoaId: string;
  nome: string;
  souEu: boolean;
  temFoto: boolean;
  /** Indicador curto abaixo do nome (saldo, no Rats). */
  indicador?: React.ReactNode;
  /** Com saldo (Rats), a pessoa aparece em uma linha com a situação e o valor. */
  saldo?: string;
  /** Permissão registrada no servidor; vale para quem criou e para os nomeados. */
  administrador?: boolean;
  /** Quem pode sair ou ser removido por quem está vendo. */
  podeSair: boolean;
}

const urlDaFoto = (tipo: TipoDeGrupo, grupoId: string, pessoaId: string) =>
  tipo === "rats" ? urlDaFotoNoRats(grupoId, pessoaId) : urlDaFotoDoMembro(grupoId, pessoaId);

export const Foto = ({ url, classe }: { url: string | null; classe: string }) =>
  url ? (
    <img className={classe} src={url} alt="" />
  ) : (
    <span className={`${classe} sem-foto`} aria-hidden="true">
      <Icone nome="person" />
    </span>
  );

export const SeloDeAdministrador = () => <span className="selo-admin">Administrador</span>;

/** Quem faz parte, em grade ou em lista; o resumo de cada pessoa é buscado quando a modal abre. */
export function GradeDeMembros({ tipo, grupoId, membros, aoMudar }: { tipo: TipoDeGrupo; grupoId: string; membros: MembroNaGrade[]; aoMudar: () => void }) {
  const [escolhido, setEscolhido] = useState<MembroNaGrade | null>(null);

  return (
    <>
      <ul className={membros.some((m) => m.saldo !== undefined) ? "lista-divisao" : "grade-membros"}>
        {membros.map((m) => (
          <li key={m.pessoaId}>
            <button type="button" onClick={() => setEscolhido(m)}>
              <Foto url={m.temFoto ? urlDaFoto(tipo, grupoId, m.pessoaId) : null} classe="foto-membro" />
              {m.saldo === undefined ? (
                <>
                  <span className="nome-membro">{m.souEu ? "Você" : nomeProprio(m.nome)}</span>
                  {m.administrador && <SeloDeAdministrador />}
                  {m.indicador}
                </>
              ) : (
                <>
                  <span className="nome-membro">
                    {nomeProprio(m.nome)}
                    {m.souEu ? " · você" : ""}
                    {m.administrador && <SeloDeAdministrador />}
                  </span>
                  <span className="situacao-da-parte">
                    <span className={`selo-situacao ${Number(m.saldo) > 0 ? "quitado" : Number(m.saldo) < 0 ? "vencido" : "pendente"}`}>
                      <Icone nome={Number(m.saldo) > 0 ? "arrow-up" : Number(m.saldo) < 0 ? "arrow-down" : "check-lg"} /> {Number(m.saldo) > 0 ? "Tem a receber" : Number(m.saldo) < 0 ? "Saldo devedor" : "Saldo zerado"}
                    </span>
                    <strong>{moeda(String(Math.abs(Number(m.saldo))))}</strong>
                  </span>
                </>
              )}
            </button>
          </li>
        ))}
      </ul>
      {escolhido && (
        <Modal titulo="Participante" aoFechar={() => setEscolhido(null)}>
          <Resumo
            tipo={tipo}
            grupoId={grupoId}
            membro={escolhido}
            aoFechar={() => setEscolhido(null)}
            aoSair={() => {
              setEscolhido(null);
              aoMudar();
            }}
          />
        </Modal>
      )}
    </>
  );
}

function Resumo({
  tipo,
  grupoId,
  membro,
  aoFechar,
  aoSair,
}: {
  tipo: TipoDeGrupo;
  grupoId: string;
  membro: MembroNaGrade;
  aoFechar: () => void;
  aoSair: () => void;
}) {
  const [perfil, setPerfil] = useState<PerfilDoMembro | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [copia, setCopia] = useState<string | null>(null);

  useEffect(() => {
    obterPerfilDoMembro(tipo, grupoId, membro.pessoaId)
      .then(setPerfil)
      .catch((f) => setErro(mensagemDe(f)));
  }, [tipo, grupoId, membro.pessoaId]);

  async function copiar(valor: string) {
    try {
      await navigator.clipboard.writeText(valor);
      setCopia("Chave PIX copiada!");
    } catch {
      setCopia("Não foi possível copiar. Selecione a chave e copie manualmente.");
    }
  }

  if (erro) return <p className="erro">{erro}</p>;
  if (!perfil) return <p className="apoio" aria-busy="true">Carregando…</p>;

  return (
    <div className="resumo-membro">
      <Foto url={perfil.temFoto ? urlDaFoto(tipo, grupoId, perfil.pessoaId) : null} classe="foto-grande" />
      <strong className="nome-destaque">{nomeProprio(perfil.nome)}</strong>
      {perfil.nomeCompleto && perfil.nomeCompleto !== perfil.nome && <span className="apoio">{nomeProprio(perfil.nomeCompleto)}</span>}
      <span className="apoio">
        {perfil.criador ? "Organizador" : "Participante"}
        {perfil.souEu ? " · você" : ""}
      </span>
      <span className="apoio">Último acesso: {perfil.ultimoAcesso ? tempoDesde(perfil.ultimoAcesso) : "sem registro"}</span>
      {membro.administrador && <SeloDeAdministrador />}
      {/* No Rats, saldo zerado não é mostrado aqui; o que há a pagar ou receber continua. */}
      {membro.saldo !== undefined && Number(membro.saldo) === 0 ? null : membro.indicador}
      {perfil.telefone && (
        <p>
          <Icone nome="telephone" rotulo="Telefone" /> {perfil.telefone}
        </p>
      )}
      {perfil.chavesPix.length === 0 && <p className="apoio">Nenhuma chave PIX cadastrada.</p>}
      {perfil.chavesPix.map((c) => (
        <div key={`${c.tipo}${c.valor}`} className="chave-pix">
          <span>
            <small>PIX ({c.tipo})</small>
            <strong>{c.valor}</strong>
          </span>
          <button type="button" onClick={() => void copiar(c.valor)} aria-label={`Copiar chave PIX ${c.tipo}`} title="Copiar">
            <Icone nome="clipboard" />
          </button>
        </div>
      ))}
      {copia && (
        <p className="dica" role="status">
          {copia}
        </p>
      )}

      {!perfil.souEu && (
        <section className="em-comum">
          <h3>Grupos em comum</h3>
          {perfil.gruposEmComum.length === 0 ? (
            <p className="apoio">Nenhum grupo em comum.</p>
          ) : (
            <ul>
              {perfil.gruposEmComum.map((g) => (
                <li key={g.id}>
                  <a href={g.tipo === "rats" ? `#/rats/${g.id}` : g.souCriador ? `#/vaquinhas/${g.id}` : `#/participo/${g.id}`} onClick={g.id === grupoId ? aoFechar : undefined}>
                    <IconeDoTipo tipo={g.tipo} /> <span>{titulo(g.nome)}</span>
                  </a>
                </li>
              ))}
            </ul>
          )}
        </section>
      )}

      {membro.podeSair && (
        <BotaoDeSaida tipo={tipo} grupoId={grupoId} pessoaId={membro.pessoaId} nome={nomeProprio(perfil.nome)} souEu={perfil.souEu} aoSair={aoSair} />
      )}
    </div>
  );
}
