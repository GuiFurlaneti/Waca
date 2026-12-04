import { useEffect, useState } from "react";
import { listarGrupos, urlDaImagemDoGrupo,type GrupoNaLista, type Ordenacao, type Pagina } from "../api";
import { Cabecalho } from "../componentes/Cabecalho";
import { BotaoInfo } from "../componentes/BotaoInfo";
import { BotaoDeConvite } from "../componentes/ConviteDoGrupo";
import { dataCurta, moeda, titulo } from "../componentes/Formato";
import { Icone, IconeAcertos, IconeDoTipo } from "../componentes/Icone";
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
  { tipo: "waquinha", nome: "Waquinha", subtitulo: "Vaquinha", explicacao: "Crie uma arrecadação com meta financeira e cotas individuais para organizar contribuições de um grupo." },
  { tipo: "rats", nome: "Rats", subtitulo: "Rateio", explicacao: "Compartilhe despesas entre participantes, registrando quem pagou e calculando automaticamente os créditos e débitos de cada pessoa." },
  { tipo: "acertos", nome: "Acertos", subtitulo: "Acertos", explicacao: "Organize valores que você tem a pagar ou receber, incluindo compromissos parcelados e controle de baixas." },
] as const;

const enderecoDe = (g: GrupoNaLista) =>
  g.tipo === "rats" ? `#/rats/${g.id}` : g.souCriador ? `#/vaquinhas/${g.id}` : `#/participo/${g.id}`;

export function Waquinhas() {
  const [dados, setDados] = useState<Pagina<GrupoNaLista> | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [criando, setCriando] = useState<"waquinha" | "rats" | null>(null);
  const [filtro, setFiltro] = useState({ busca: "", ordenacao: "recentes" as Ordenacao, pagina: 1, tamanho: 10 });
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
      <h1>Waquinhas</h1>
      {aviso && (
        <p className="dica" role="status">
          {aviso}
        </p>
      )}
      <div className="criar tres">
        {CRIACOES.map((c) => (
          <div key={c.tipo} className="criar-item">
            <button type="button" className="criar-card" onClick={() => (c.tipo === "acertos" ? (window.location.hash = "#/acertos") : setCriando(c.tipo))}>
              {c.tipo === "acertos" ? <IconeAcertos /> : <IconeDoTipo tipo={c.tipo} />}
              <strong>{c.nome}</strong>
              <small>{c.subtitulo}</small>
            </button>
            <BotaoInfo rotulo={`O que é ${c.nome}`} texto={c.explicacao} />
          </div>
        ))}
      </div>
      <NovaWaquinha aberto={criando === "waquinha"} aoFechar={() => setCriando(null)} />
      <NovoRats aberto={criando === "rats"} aoFechar={() => setCriando(null)} />

      <ConvitesDeRats aoMudar={() => setRecarga((n) => n + 1)} />

      <div className="filtros">
        <input
          type="search"
          aria-label="Buscar por nome"
          placeholder="Buscar por nome"
          maxLength={80}
          value={filtro.busca}
          onChange={(e) => setFiltro({ ...filtro, busca: e.target.value, pagina: 1 })}
        />
        <select aria-label="Ordenar" value={filtro.ordenacao} onChange={(e) => setFiltro({ ...filtro, ordenacao: e.target.value as Ordenacao, pagina: 1 })}>
          {ORDENACOES.map((o) => (
            <option key={o.valor} value={o.valor}>
              {o.texto}
            </option>
          ))}
        </select>
        <select aria-label="Itens por página" value={filtro.tamanho} onChange={(e) => setFiltro({ ...filtro, tamanho: Number(e.target.value), pagina: 1 })}>
          {[10, 15, 20].map((n) => (
            <option key={n} value={n}>
              {n} por página
            </option>
          ))}
        </select>
      </div>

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
        <p className="vazio">
          {filtro.busca.trim() ? `Nenhum grupo com “${filtro.busca.trim()}”. Tente outro nome.` : "Você ainda não faz parte de nenhum grupo. Crie o primeiro acima."}
        </p>
      ) : (
        <ul className="grupos">
          {dados.itens.map((g) => (
            <li key={`${g.tipo}-${g.id}`} className={g.pendencias > 0 ? "com-pendencia" : undefined}>
              <a href={enderecoDe(g)}>
                {g.temImagem ? (
                  <img className="miniatura" src={urlDaImagemDoGrupo(g.tipo, g.id)} alt="" />
                ) : (
                  <span className="icone-categoria">
                    <IconeDoTipo tipo={g.tipo} />
                  </span>
                )}
                <span className="grupo-corpo">
                  <strong>{titulo(g.nome)}</strong>
                  <span className="apoio">
                    {g.temImagem && <IconeDoTipo tipo={g.tipo} />} {g.tipo === "rats" ? "Rats" : "Waquinha"} · <Icone nome="people" rotulo="Participantes" />{" "}
                    {g.participantes} · {dataCurta(g.atualizadoEm)}
                  </span>
                  <span className="grupo-valores">
                    {g.tipo === "rats" ? (
                      <>
                        Despesas {moeda(g.despesas ?? "0")} · <SaldoDoRats saldo={g.saldo ?? "0"} />
                      </>
                    ) : (
                      <>
                        {moeda(g.arrecadado ?? "0")} de {moeda(g.combinado ?? "0")}
                        {g.aPagar !== null &&
                          (Number(g.aPagar) > 0 ? (
                            <span className="devendo">
                              {" "}
                              · <Icone nome="arrow-down" /> Você deve {moeda(g.aPagar)}
                            </span>
                          ) : (
                            <span className="em-dia">
                              {" "}
                              · <Icone nome="check-lg" /> Em dia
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
