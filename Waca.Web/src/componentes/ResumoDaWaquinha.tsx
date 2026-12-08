import { useEffect, useState } from "react";
import { listarMembros, urlDaFotoDoMembro, urlDaImagemDoGrupo, type CabecalhoDoGrupo, type Membro } from "../api";
import { mensagemDe } from "../mensagens";
import { categoria } from "./Categorias";
import { moeda, nomeProprio, titulo } from "./Formato";
import { Foto, SeloDeAdministrador } from "./GradeDeMembros";
import { Modal } from "./Modal";
import { cotaQuitada } from "./SituacaoDaCota";

/** Resumo da Waquinha, aberto pelo menu do grupo. */
export function ModalDoResumo({ id, dados, imagem, aoFechar }: { id: string; dados: CabecalhoDoGrupo; imagem: number; aoFechar: () => void }) {
  return (
    <Modal titulo="Resumo da Waquinha" aoFechar={aoFechar}>
      <Resumo id={id} dados={dados} imagem={imagem} />
    </Modal>
  );
}

function Resumo({ id, dados, imagem }: { id: string; dados: CabecalhoDoGrupo; imagem: number }) {
  const [membros, setMembros] = useState<Membro[] | null>(null);
  const [erro, setErro] = useState<string | null>(null);

  // Buscado a cada abertura: os valores são os do momento.
  useEffect(() => {
    listarMembros(id)
      .then(setMembros)
      .catch((f) => setErro(mensagemDe(f)));
  }, [id]);

  return (
    <div className="resumo-waquinha">
      {dados.temImagem && <img className="capa" src={urlDaImagemDoGrupo("waquinha", id, imagem)} alt="" />}
      <h3>{titulo(dados.nome)}</h3>
      {dados.descricao && <p className="apoio">{dados.descricao}</p>}
      <dl>
        <div>
          <dt>Categoria</dt>
          <dd>{dados.categoria ? categoria(dados.categoria).nome : "Não definida"}</dd>
        </div>
        <div>
          <dt>Participantes</dt>
          <dd>{dados.participantes}</dd>
        </div>
        <div>
          <dt>Valor estimado</dt>
          <dd>{dados.valorProspectado ? moeda(dados.valorProspectado) : "Não definido"}</dd>
        </div>
        <div>
          <dt>Total arrecadado</dt>
          <dd>{moeda(dados.arrecadado ?? "0")}</dd>
        </div>
      </dl>
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      {!membros && !erro && (
        <p className="apoio" aria-busy="true">
          Carregando…
        </p>
      )}
      {membros && !dados.souCriador && <p className="apoio">Você vê só os valores da sua contribuição; os dos demais ficam com o organizador.</p>}
      {membros && (
        <ul className="resumo-pessoas">
          {membros.map((m) => (
            <li key={m.pessoaId}>
              <Foto url={m.temFoto ? urlDaFotoDoMembro(id, m.pessoaId) : null} classe="foto-membro" />
              <div>
                <strong>{m.souEu ? "Você" : nomeProprio(m.nome)}</strong>{" "}
                {m.administrador && <SeloDeAdministrador />}{" "}
                {m.cota && <span className={cotaQuitada(m.cota) ? "etiqueta aceito" : "etiqueta pendente"}>{cotaQuitada(m.cota) ? "Contribuição quitada" : "Em aberto"}</span>}
                {m.cota ? (
                  <dl>
                    <div>
                      <dt>Combinado</dt>
                      <dd>{moeda(m.cota.cota)}</dd>
                    </div>
                    <div>
                      <dt>Pago</dt>
                      <dd>{moeda(m.cota.pago)}</dd>
                    </div>
                    <div>
                      <dt>Falta</dt>
                      <dd>{moeda(m.cota.restante)}</dd>
                    </div>
                  </dl>
                ) : (
                  (dados.souCriador || m.souEu) && <p className="apoio">Sem contribuição definida nesta Waquinha.</p>
                )}
              </div>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
