import { useEffect, useState } from "react";
import { listarEdicoes, obterSituacao, type EdicaoDoGrupo, type Pagina, type SituacaoDoGrupo, type TipoDeGrupo } from "../api";
import { mensagemDe } from "../mensagens";
import { dataHora, moeda, nomeProprio } from "./Formato";
import { Modal } from "./Modal";
import { Paginacao } from "./Paginacao";
import { DetalhesDaPendencia } from "./Pendencias";
import { Recolhivel } from "./Recolhivel";

/** Fim da tela: o que é histórico ou já foi resolvido. Nada some, só perde destaque. */
export function AreaSecundaria({ tipo, grupoId }: { tipo: TipoDeGrupo; grupoId: string }) {
  const [dados, setDados] = useState<SituacaoDoGrupo | null>(null);
  const [aberta, setAberta] = useState<string | null>(null);
  const [erro, setErro] = useState<string | null>(null);

  useEffect(() => {
    obterSituacao(tipo, grupoId)
      .then(setDados)
      .catch((f) => setErro(mensagemDe(f)));
  }, [tipo, grupoId]);

  const resolvidas = dados?.pendencias.filter((p) => p.decisao) ?? [];
  const saidas = dados?.saidas ?? [];
  const escolhida = resolvidas.find((p) => p.id === aberta);

  return (
    <div className="area-secundaria">
      {erro && <p className="erro">{erro}</p>}
      {saidas.length > 0 && (
        <Recolhivel titulo="Ex-participantes" icone="person-dash" quantidade={saidas.length}>
          <ul className="lista">
            {saidas.map((s) => (
              <li key={s.id} className="item">
                <strong>{nomeProprio(s.nome)}</strong>
                <span className="apoio">
                  {s.voluntaria ? "Saiu por conta própria" : `Removido por ${nomeProprio(s.autorNome)}`} em {dataHora(s.em)}
                </span>
                {s.observacao && <span className="apoio">Observação: {s.observacao}</span>}
              </li>
            ))}
          </ul>
        </Recolhivel>
      )}
      {resolvidas.length > 0 && (
        <Recolhivel titulo="Pendências resolvidas" icone="check2-square" quantidade={resolvidas.length}>
          <ul className="lista">
            {resolvidas.map((p) => (
              <li key={p.id}>
                <button type="button" className="linha" onClick={() => setAberta(p.id)}>
                  <span>
                    {nomeProprio(p.nome)}: {moeda(p.valor)} {p.decisao === "ignorada" ? "assumido" : "redistribuído"}
                  </span>
                </button>
              </li>
            ))}
          </ul>
        </Recolhivel>
      )}
      <Recolhivel titulo="Alterações do grupo" icone="clock-history">
        <Edicoes tipo={tipo} grupoId={grupoId} />
      </Recolhivel>
      {escolhida && dados && (
        <Modal titulo={`Pendência de ${nomeProprio(escolhida.nome)}`} aoFechar={() => setAberta(null)}>
          <DetalhesDaPendencia tipo={tipo} grupoId={grupoId} pendencia={escolhida} souCriador={dados.souCriador} aoDecidir={async () => setAberta(null)} />
        </Modal>
      )}
    </div>
  );
}

function Edicoes({ tipo, grupoId }: { tipo: TipoDeGrupo; grupoId: string }) {
  const [pagina, setPagina] = useState(1);
  const [dados, setDados] = useState<Pagina<EdicaoDoGrupo> | null>(null);
  const [erro, setErro] = useState<string | null>(null);

  useEffect(() => {
    listarEdicoes(tipo, grupoId, pagina)
      .then(setDados)
      .catch((f) => setErro(mensagemDe(f)));
  }, [tipo, grupoId, pagina]);

  if (erro) return <p className="erro">{erro}</p>;
  if (!dados) return <p className="apoio">Carregando…</p>;
  if (dados.total === 0) return <p className="vazio">Nenhuma alteração registrada.</p>;
  return (
    <>
      <ul className="lista">
        {dados.itens.map((e) => (
          <li key={e.id} className="item">
            <strong>{e.detalhe}</strong>
            <span className="apoio">
              {nomeProprio(e.autorNome)} em {dataHora(e.em)}
            </span>
          </li>
        ))}
      </ul>
      <Paginacao pagina={dados.pagina} total={dados.total} totalDePaginas={dados.totalDePaginas} aoMudar={setPagina} />
    </>
  );
}
