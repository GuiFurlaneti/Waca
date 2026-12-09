import { useEffect, useState } from "react";
import { listarGrupos, urlDaImagemDoGrupo,type GrupoNaLista, type Ordenacao, type Pagina } from "../api";
import { Cabecalho } from "../componentes/Cabecalho";
import { MODOS, PainelDoModo } from "../componentes/Modos";
import { BotaoDeConvite } from "../componentes/ConviteDoGrupo";
import { dataCurta, moeda, titulo } from "../componentes/Formato";
import { Icone, IconeDoTipo } from "../componentes/Icone";
import { ConvitesDeRats, NovoRats, SaldoDoRats } from "../componentes/ListaDeRats";
import { NovaWaquinha } from "../componentes/NovaWaquinha";
import { Paginacao } from "../componentes/Paginacao";
import { mensagemDe } from "../mensagens";

const ORDENACOES: { valor: Ordenacao; texto: string }[] = [
  { valor: "recentes", texto: "Mais recentes" },
  { valor: "antigos", texto: "Mais antigos" },
  { valor: "az", texto: "A–Z" },
  { valor: "za", texto: "Z–A" },
];

const CRIACOES = [
  { tipo: "waquinha", subtitulo: "Juntar para um objetivo" },
  { tipo: "rats", subtitulo: "Dividir uma despesa" },
] as const;

const FILTROS = [
  { valor: "", texto: "Todos" },
  { valor: "waquinha", texto: "Vaquinhas" },
  { valor: "rats", texto: "Rateios" },
] as const;

const enderecoDe = (g: GrupoNaLista) =>
  g.tipo === "rats" ? `#/rats/${g.id}` : g.souCriador ? `#/vaquinhas/${g.id}` : `#/participo/${g.id}`;

/** Capa do grupo na lista; sem imagem ou com imagem indisponível, o ícone do tipo ocupa o mesmo espaço. */
function Miniatura({ grupo }: { grupo: GrupoNaLista }) {
  const [falhou, setFalhou] = useState(false);
  return grupo.temImagem && !falhou ? (
    <img className="miniatura" src={urlDaImagemDoGrupo(grupo.tipo, grupo.id)} alt="" onError={() => setFalhou(true)} />
  ) : (
    <span className="icone-categoria">
      <IconeDoTipo tipo={grupo.tipo} />
    </span>
  );
}

export function Waquinhas({ criar }: { criar?: "waquinha" | "rats" }) {
  const [dados, setDados] = useState<Pagina<GrupoNaLista> | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [criando, setCriando] = useState<"waquinha" | "rats" | null>(null);
  const [conhecendo, setConhecendo] = useState<"waquinha" | "rats" | null>(null);

  // Endereço "#/waquinhas/criar/<modo>": abre o formulário uma vez e volta ao endereço da lista.
  useEffect(() => {
    if (!criar) return;
    setCriando(criar);
    window.history.replaceState(null, "", "#/waquinhas");
  }, [criar]);
  const [filtro, setFiltro] = useState({ busca: "", tipo: "" as "" | "waquinha" | "rats", ordenacao: "recentes" as Ordenacao, pagina: 1, tamanho: 10 });
  const [recarga, setRecarga] = useState(0);
  // Aviso deixado pela tela anterior (por exemplo, depois de excluir um grupo).
  const [aviso] = useState(() => window.sessionStorage.getItem("waca:aviso"));
  useEffect(() => window.sessionStorage.removeItem("waca:aviso"), []);

  useEffect(() => {
    let atual = true;
    // Pequena espera para não consultar a cada tecla; respostas antigas são descartadas.
    const espera = window.setTimeout(() => {
      listarGrupos(filtro)
        .then((d) => {
          if (!atual) return;
          setErro(null);
          setDados(d);
        })
        .catch((f) => atual && setErro(mensagemDe(f)));
    }, 250);
    return () => {
      atual = false;
      window.clearTimeout(espera);
    };
  }, [filtro, recarga]);

  return (
    <main className="pagina">
      <Cabecalho />
      <h1>Grupos</h1>
      <p className="apoio">Um lugar para os planos que vocês fazem juntos.</p>
      {aviso && (
        <p className="dica" role="status">
          {aviso}
        </p>
      )}
      <div className="criar">
        {CRIACOES.map((c) => (
          <div key={c.tipo} className="criar-item">
            <button type="button" className={`criar-card ${c.tipo}`} onClick={() => setCriando(c.tipo)}>
              <IconeDoTipo tipo={c.tipo} />
              <strong>Criar {MODOS[c.tipo].titulo}</strong>
              <small>{c.subtitulo}</small>
            </button>
            <button type="button" className="info" aria-label={`Conhecer ${MODOS[c.tipo].titulo}`} aria-haspopup="dialog" onClick={() => setConhecendo(c.tipo)}>
              <Icone nome="info-circle" />
            </button>
          </div>
        ))}
      </div>
      <NovaWaquinha aberto={criando === "waquinha"} aoFechar={() => setCriando(null)} />
      <NovoRats aberto={criando === "rats"} aoFechar={() => setCriando(null)} />
      {conhecendo && (
        <PainelDoModo
          modo={conhecendo}
          aoFechar={() => setConhecendo(null)}
          aoAgir={() => {
            setConhecendo(null);
            setCriando(conhecendo);
          }}
        />
      )}

      <ConvitesDeRats aoMudar={() => setRecarga((n) => n + 1)} />

      <h2>Meus grupos</h2>
      <label htmlFor="buscar-grupo">Buscar grupo</label>
      <div className="filtros">
        <input
          id="buscar-grupo"
          type="search"
          placeholder="Nome do grupo"
          maxLength={80}
          value={filtro.busca}
          onChange={(e) => setFiltro({ ...filtro, busca: e.target.value, pagina: 1 })}
        />
      </div>
      <div className="abas" role="group" aria-label="Filtrar grupos">
        {FILTROS.map((f) => (
          <button key={f.valor} type="button" aria-pressed={filtro.tipo === f.valor} onClick={() => setFiltro({ ...filtro, tipo: f.valor, pagina: 1 })}>
            {f.texto}
          </button>
        ))}
      </div>
      <details className="ordenar-e-exibir">
        <summary>
          Ordenar e exibir <span className="apoio">{ORDENACOES.find((o) => o.valor === filtro.ordenacao)?.texto} · {filtro.tamanho} por página</span>
        </summary>
        <div className="filtros">
          <label>
            Ordenar por
            <select value={filtro.ordenacao} onChange={(e) => setFiltro({ ...filtro, ordenacao: e.target.value as Ordenacao, pagina: 1 })}>
              {ORDENACOES.map((o) => (
                <option key={o.valor} value={o.valor}>
                  {o.texto}
                </option>
              ))}
            </select>
          </label>
          <label>
            Grupos por página
            <select value={filtro.tamanho} onChange={(e) => setFiltro({ ...filtro, tamanho: Number(e.target.value), pagina: 1 })}>
              {[10, 15, 20].map((n) => (
                <option key={n} value={n}>
                  {n} por página
                </option>
              ))}
            </select>
          </label>
        </div>
      </details>

      {erro ? (
        <div role="alert">
          <p className="erro">{erro}</p>
          <button className="secundario" onClick={() => setRecarga((n) => n + 1)}>
            Tentar de novo
          </button>
        </div>
      ) : dados === null ? (
        <p className="apoio" aria-busy="true">
          Carregando…
        </p>
      ) : dados.itens.length === 0 ? (
        filtro.busca.trim() || filtro.tipo ? (
          <div className="vazio-busca">
            <strong>Nenhum grupo encontrado</strong>
            <p>Tente outro nome ou ajuste os filtros.</p>
            <button type="button" className="secundario" onClick={() => setFiltro({ ...filtro, busca: "", tipo: "", pagina: 1 })}>
              Limpar busca e filtros
            </button>
          </div>
        ) : (
          <div className="vazio-ilustrado">
            <img src="/ilustracoes/EMPTY-01-sem-grupos.webp" alt="" width={640} height={364} />
            <strong>Qual vai ser o primeiro plano?</strong>
            <p>Crie uma Vaquinha ou um Rateio para começar.</p>
            <div>
              <button type="button" className="principal pequeno" onClick={() => setCriando("waquinha")}>
                Criar Vaquinha
              </button>
              <button type="button" className="secundario" onClick={() => setCriando("rats")}>
                Criar Rateio
              </button>
            </div>
          </div>
        )
      ) : (
        <ul className="grupos">
          {dados.itens.map((g) => (
            <li key={`${g.tipo}-${g.id}`} className={g.pendencias > 0 ? "com-pendencia" : undefined}>
              <a href={enderecoDe(g)}>
                <Miniatura grupo={g} />
                <span className="grupo-corpo">
                  <strong>{titulo(g.nome)}</strong>
                  <span className="apoio grupo-meta">
                    <span>
                      {g.temImagem && <IconeDoTipo tipo={g.tipo} />} {g.tipo === "rats" ? "Rateio" : "Vaquinha"}
                    </span>
                    <span>
                      <Icone nome="people" rotulo="Participantes" /> {g.participantes}
                    </span>
                    <span>{dataCurta(g.atualizadoEm)}</span>
                  </span>
                  <span className="grupo-valores">
                    {g.tipo === "rats" ? (
                      <>
                        <span>Despesas {moeda(g.despesas ?? "0")}</span>
                        <SaldoDoRats saldo={g.saldo ?? "0"} />
                      </>
                    ) : (
                      <>
                        <span>
                          {moeda(g.arrecadado ?? "0")} de {moeda(g.combinado ?? "0")}
                        </span>
                        {g.aPagar !== null &&
                          (Number(g.aPagar) > 0 ? (
                            <span className="devendo">
                              <Icone nome="arrow-down" /> Saldo devedor {moeda(g.aPagar)}
                            </span>
                          ) : (
                            <span className="em-dia">
                              <Icone nome="check-lg" /> Em dia
                            </span>
                          ))}
                      </>
                    )}
                  </span>
                  {g.pendencias > 0 && (
                    <span className="selo-alerta">
                      <Icone nome="exclamation-triangle" /> {g.pendencias === 1 ? "1 pendência" : `${g.pendencias} pendências`}
                    </span>
                  )}
                </span>
              </a>
              {(g.tipo === "rats" || g.souCriador) && <BotaoDeConvite tipo={g.tipo} id={g.id} nome={g.nome} />}
            </li>
          ))}
        </ul>
      )}
      {dados && <Paginacao pagina={dados.pagina} total={dados.total} totalDePaginas={dados.totalDePaginas} aoMudar={(pagina) => setFiltro({ ...filtro, pagina })} />}
    </main>
  );
}
