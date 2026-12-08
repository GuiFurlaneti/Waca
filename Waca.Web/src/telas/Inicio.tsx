import { useEffect, useState } from "react";
import { listarPlanos, obterPainel, obterPerfil, urlDaImagemDoGrupo, type GrupoNaLista, type Painel, type Perfil, type Vencimento } from "../api";
import { Cabecalho } from "../componentes/Cabecalho";
import { categoria, IconeDaCategoria } from "../componentes/Categorias";
import { ConvitesRecebidos } from "../componentes/ConvitesRecebidos";
import { dia, moeda, nomeProprio, registro, titulo } from "../componentes/Formato";
import { EvolucaoDoSaldo } from "../componentes/Graficos";
import { Icone, IconeAcertos, IconeDoTipo } from "../componentes/Icone";
import { ConvitesDeRats, NovoRats } from "../componentes/ListaDeRats";
import { NovaWaquinha } from "../componentes/NovaWaquinha";
import { mensagemDe } from "../mensagens";
import { marcarOrigem } from "../componentes/Movimento";

const PLANOS_NA_TELA = 3;

/** Abrir uma parcela guarda onde a pessoa estava, para voltar ao mesmo ponto. */
function abrirParcela() {
  marcarOrigem("Início");
  window.sessionStorage.setItem("waca:inicio-posicao", String(window.scrollY));
}

const rota = (g: GrupoNaLista) => (g.tipo === "rats" ? `#/rats/${g.id}` : g.souCriador ? `#/vaquinhas/${g.id}` : `#/participo/${g.id}`);
const direcao = (v: Vencimento) => (v.tipo === "pagar" ? "A pagar" : "A receber");

/** A navegação é por endereço depois do `#`; para rolar até uma seção, o foco vai direto ao título dela. */
function irPara(id: string) {
  const alvo = document.getElementById(id);
  alvo?.scrollIntoView({ block: "start" });
  alvo?.focus({ preventScroll: true });
}

function Cabeca({ id, titulo: texto, href, link }: { id: string; titulo: string; href: string; link: string }) {
  return (
    <div className="r03-section-head">
      <h2 id={id} tabIndex={-1}>
        {texto}
      </h2>
      <a className="btn quiet r03-text-link" href={href}>
        {link}
        <Icone nome="chevron-right" />
      </a>
    </div>
  );
}

/** Quanto a pessoa tem a receber (positivo) ou deve (negativo) no grupo; nulo para quem só organiza. */
function saldoNoPlano(g: GrupoNaLista): number | null {
  if (g.tipo === "rats") return Number(g.saldo ?? 0);
  return g.aPagar === null ? null : -Number(g.aPagar);
}

function Plano({ grupo }: { grupo: GrupoNaLista }) {
  const [semImagem, setSemImagem] = useState(false);
  const rats = grupo.tipo === "rats";
  const capa = grupo.temImagem && !semImagem;
  const saldo = saldoNoPlano(grupo);
  return (
    <li className={`card r071-plan ${rats ? "rateio" : "vaquinha"}`}>
      <a className="entry" href={rota(grupo)}>
        {capa ? (
          <img className="r071-plan-cover" src={urlDaImagemDoGrupo(rats ? "rats" : "waquinha", grupo.id)} alt="" onError={() => setSemImagem(true)} />
        ) : (
          <span className="r071-plan-cover sem-capa" aria-hidden="true">
            <IconeDoTipo tipo={rats ? "rats" : "waquinha"} />
          </span>
        )}
        <span className="r071-plan-copy">
          <span className="r071-plan-type">
            <span className="symbol">
              <IconeDoTipo tipo={rats ? "rats" : "waquinha"} />
            </span>
            <span>
              {rats ? "Rats" : "Waquinha"} · {grupo.participantes} {grupo.participantes === 1 ? "participante" : "participantes"}
            </span>
          </span>
          <strong className="r071-plan-name">{titulo(grupo.nome)}</strong>
          <span className="r071-plan-money">
            {rats ? "Despesas" : "Arrecadado"} <span className="money">{moeda((rats ? grupo.despesas : grupo.arrecadado) ?? "0")}</span>
          </span>
          <span className="group-summary">
            {saldo === null ? (
              "Você organiza"
            ) : saldo === 0 ? (
              "Saldo zerado"
            ) : (
              <span className={saldo > 0 ? "positive" : "negative"}>
                {saldo > 0 ? "↑ A receber " : "↓ Saldo devedor "}
                <span className="money">{moeda(String(Math.abs(saldo)))}</span>
              </span>
            )}
          </span>
        </span>
        <Icone nome="chevron-right" />
      </a>
    </li>
  );
}

function Relatorios({ painel, escopo }: { painel: Painel; escopo: string }) {
  const totalGasto = painel.categorias.reduce((soma, c) => soma + Number(c.valor), 0);
  return (
    <details className="card r03-reports">
      <summary>
        <span>
          <strong role="heading" aria-level={2}>
            Relatórios financeiros
          </strong>
          <small>{escopo}</small>
        </span>
        <Icone nome="chevron-right" />
      </summary>
      <div className="r03-report-body">
        <section aria-labelledby="categorias">
          <h3 id="categorias">Gastos por categoria</h3>
          <p className="r03-muted">Quanto foi registrado como pago em cada categoria.</p>
          {painel.categorias.length === 0 ? (
            <p className="r03-muted">Nenhum gasto registrado.</p>
          ) : (
            <div className="category-grid">
              {painel.categorias.map((c) => {
                const parte = Math.round((Number(c.valor) / totalGasto) * 100);
                return (
                  <div key={c.categoria} className="card category-card">
                    <span className="chip-icon">
                      <IconeDaCategoria codigo={c.categoria} />
                    </span>
                    <span className="small">{categoria(c.categoria).nome}</span>
                    <strong>
                      <span className="money">{moeda(c.valor)}</span>
                    </strong>
                    <progress max={100} value={parte} aria-label={`${categoria(c.categoria).nome}, ${parte}%`} />
                    <span className="r03-muted">{parte}%</span>
                  </div>
                );
              })}
            </div>
          )}
        </section>

        {painel.principaisGastos.length > 0 && (
          <section aria-labelledby="principais">
            <h3 id="principais">Maiores gastos</h3>
            <ul className="simple-list">
              {painel.principaisGastos.map((g, i) => (
                <li key={i} className="item-line">
                  <IconeDaCategoria codigo={g.categoria} />
                  <span className="entry-text">
                    <strong>{g.descricao}</strong>
                    <span className="r03-muted">
                      {g.grupo} · {dia(g.data)}
                    </span>
                  </span>
                  <strong>
                    <span className="money">{moeda(g.valor)}</span>
                  </strong>
                </li>
              ))}
            </ul>
          </section>
        )}

        {painel.evolucao.length > 0 && (
          <section aria-labelledby="evolucao">
            <h3 id="evolucao">Evolução do saldo</h3>
            <EvolucaoDoSaldo pontos={painel.evolucao} />
          </section>
        )}

        {painel.movimentos.length > 0 && (
          <section aria-labelledby="movimentos">
            <h3 id="movimentos">Movimentações</h3>
            <ul className="simple-list">
              {painel.movimentos.slice(0, 6).map((m, i) => (
                <li key={i} className="item-line">
                  <span className="entry-text">
                    <strong>{m.descricao}</strong>
                    <span className="r03-muted">
                      {m.grupo} · {registro(m.quando)}
                    </span>
                  </span>
                  <strong className={Number(m.efeito) < 0 ? "devendo" : "em-dia"}>
                    <span className="money">
                      {Number(m.efeito) > 0 ? "+" : "−"}
                      {moeda(String(Math.abs(Number(m.efeito))))}
                    </span>
                  </strong>
                </li>
              ))}
            </ul>
          </section>
        )}
      </div>
    </details>
  );
}

/** Início. Todos os números vêm calculados do servidor. */
export function Inicio() {
  const [perfil, setPerfil] = useState<Perfil | null>(null);
  const [painel, setPainel] = useState<Painel | null>(null);
  const [planos, setPlanos] = useState<GrupoNaLista[] | null>(null);
  const [filtro, setFiltro] = useState("");
  const [erro, setErro] = useState<string | null>(null);
  const [versao, setVersao] = useState(0);
  const [criando, setCriando] = useState<"waquinha" | "rats" | null>(null);

  useEffect(() => {
    // Sem o perfil a saudação apenas fica sem o nome.
    obterPerfil()
      .then(setPerfil)
      .catch(() => setPerfil(null));
  }, []);

  useEffect(() => {
    let atual = true;
    setErro(null);
    obterPainel(filtro)
      // Com um grupo escolhido, ele é procurado pelo nome: pode não estar entre os mais recentes.
      .then(async (p) => [p, await listarPlanos(p.todosOsGrupos.find((g) => g.id === filtro)?.nome ?? "")] as const)
      .then(([p, g]) => {
        if (!atual) return;
        setPainel(p);
        setPlanos(g.itens);
      })
      .catch((f) => atual && setErro(mensagemDe(f)));
    return () => {
      atual = false;
    };
  }, [filtro, versao]);

  const recarregar = () => setVersao((v) => v + 1);
  // Apelido escolhido aparece inteiro; igual ao nome completo (o preenchimento inicial), a saudação usa o primeiro nome.
  const nome = perfil?.apelido && perfil.apelido !== perfil.nome ? perfil.apelido : perfil?.nome?.split(" ")[0];

  const pronto = painel !== null && planos !== null;
  const primeiroUso = pronto && planos.length === 0 && !painel.acertos.tem;

  useEffect(() => {
    if (!pronto) return;
    const posicao = window.sessionStorage.getItem("waca:inicio-posicao");
    if (posicao === null) return;
    window.sessionStorage.removeItem("waca:inicio-posicao");
    window.scrollTo(0, Number(posicao));
  }, [pronto]);
  const acertos = painel?.acertos;
  const urgente = acertos?.vencimentos[0];
  const outros = (acertos?.vencimentos.length ?? 0) - 1;

  const doEscolhido = filtro ? planos?.filter((g) => g.id === filtro) : planos;
  const escopo = painel?.todosOsGrupos.find((g) => g.id === filtro)?.nome ?? "Todos os grupos";
  const dosGrupos = painel?.origens.filter((o) => o.origem !== "acertos") ?? [];
  const aReceber = dosGrupos.reduce((soma, o) => soma + Math.round(Number(o.aReceber) * 100), 0) / 100;
  const pendente = dosGrupos.reduce((soma, o) => soma + Math.round(Number(o.aPagar) * 100), 0) / 100;
  const saldo = Math.round((aReceber - pendente) * 100) / 100;
  const temResumo = (painel?.todosOsGrupos.length ?? 0) > 0;

  return (
    <main className="pagina">
      <Cabecalho />
      <div className="inicio">
        <div className="r03 r071-home">
          <header className="r071-welcome">
            {!primeiroUso && <p>Olá{nome ? `, ${nomeProprio(nome)}` : ""}!</p>}
            <h1>Qual é o próximo plano?</h1>
            {perfil && !perfil.nome && <a href="#/perfil">Complete seu perfil</a>}
          </header>

          <section className="r071-shortcuts" aria-label="Acessos rápidos">
            <button type="button" className="r071-shortcut vaquinha" aria-label="Criar Waquinha" onClick={() => setCriando("waquinha")}>
              <span className="symbol">
                <IconeDoTipo tipo="waquinha" />
              </span>
              <strong>Waquinha</strong>
              <span>Criar grupo</span>
            </button>
            <button type="button" className="r071-shortcut rateio" aria-label="Criar Rats" onClick={() => setCriando("rats")}>
              <span className="symbol">
                <IconeDoTipo tipo="rats" />
              </span>
              <strong>Rats</strong>
              <span>Criar grupo</span>
            </button>
            <a className="r071-shortcut acertos" href="#/acertos">
              <span className="symbol">
                <IconeAcertos />
              </span>
              <strong>Acertos</strong>
              <span>Consultar</span>
            </a>
          </section>
          <NovaWaquinha aberto={criando === "waquinha"} aoFechar={() => setCriando(null)} />
          <NovoRats aberto={criando === "rats"} aoFechar={() => setCriando(null)} />

          {erro && (
            <div role="alert">
              <p className="erro">{erro}</p>
              <button type="button" className="btn secondary" onClick={recarregar}>
                Tentar de novo
              </button>
            </div>
          )}

          <ConvitesRecebidos aoMudar={recarregar} />
          <ConvitesDeRats aoMudar={recarregar} />

          {!pronto && !erro && (
            <p className="card empty" aria-busy="true">
              Carregando…
            </p>
          )}

          {pronto && acertos && (
            <>
              {primeiroUso ? (
                <section className="r12-first-acerto" aria-labelledby="primeiro-acerto">
                  <div>
                    <h2 id="primeiro-acerto">Organize um compromisso</h2>
                    <p>Registre o que você tem a pagar ou a receber.</p>
                  </div>
                  <a className="btn primary" href="#/acertos/novo">
                    Novo acerto
                  </a>
                </section>
              ) : (
                <div>
                  {urgente && (
                    <a className={`r071-attention${urgente.data < acertos.hoje ? " is-overdue" : ""}`} href={`#/acertos/${urgente.id}`} onClick={abrirParcela}>
                      <span className="r071-attention-icon">
                        <Icone nome="hourglass-split" />
                      </span>
                      <span className="r071-attention-copy">
                        <strong>{urgente.data < acertos.hoje ? "Parcela vencida" : "Próximo vencimento"}</strong>
                        <span>{urgente.descricao}</span>
                      </span>
                      <span className="r071-attention-value">
                        <strong>
                          <span className="money">{moeda(urgente.valor)}</span>
                        </strong>
                        <span>{direcao(urgente)}</span>
                      </span>
                      <Icone nome="chevron-right" />
                    </a>
                  )}
                  <div className="r08-home-links">
                    {outros > 0 && (
                      <button type="button" className="btn quiet" onClick={() => irPara("vencimentos")}>
                        Ver mais {outros} {outros === 1 ? "vencimento" : "vencimentos"}
                        <Icone nome="chevron-right" />
                      </button>
                    )}
                  </div>
                  {temResumo && (
                    <button type="button" className="ir-ao-resumo" onClick={() => irPara("resumo-dos-grupos")}>
                      <span>Resumo dos grupos</span>
                      <Icone nome="chevron-down" />
                    </button>
                  )}
                </div>
              )}

              <section className="r071-plans-section" aria-labelledby="meus-planos">
                <Cabeca id="meus-planos" titulo="Meus planos" href="#/waquinhas" link="Ver todos os grupos" />
                {filtro && <p className="r071-plan-scope">Mostrando o grupo {titulo(escopo)}</p>}
                {doEscolhido && doEscolhido.length > 0 ? (
                  <ul className={`r071-plans${filtro ? " is-filtered" : ""}`}>
                    {doEscolhido.slice(0, PLANOS_NA_TELA).map((g) => (
                      <Plano key={g.id} grupo={g} />
                    ))}
                  </ul>
                ) : (
                  <div className="card empty r094-empty">
                    <img className="r094-art" src="/ilustracoes/EMPTY-01-sem-grupos.webp" alt="" />
                    <strong>Qual vai ser o primeiro plano?</strong>
                    <p>Crie uma Waquinha ou um Rats para começar.</p>
                    <div className="r094-state-actions">
                      <button type="button" className="btn primary" onClick={() => setCriando("waquinha")}>
                        Criar Waquinha
                      </button>
                      <button type="button" className="btn secondary" onClick={() => setCriando("rats")}>
                        Criar Rats
                      </button>
                    </div>
                  </div>
                )}
              </section>

              <section aria-labelledby="vencimentos">
                <Cabeca id="vencimentos" titulo="Próximos vencimentos" href="#/acertos" link="Ver em Acertos" />
                <p className="r03-muted r03-due-period">
                  Parcelas vencidas ou com vencimento até <time dateTime={acertos.ate}>{dia(acertos.ate)}</time>. Referência{" "}
                  <time dateTime={acertos.hoje}>{dia(acertos.hoje)}</time>.
                </p>
                {acertos.vencimentos.length > 0 ? (
                  <ul className="card r03-due-list">
                    {acertos.vencimentos.map((v) => (
                      <li key={v.id}>
                        <a className="r03-due-card" href={`#/acertos/${v.id}`} onClick={abrirParcela}>
                          <span className="r03-due-info">
                            <strong>{v.descricao}</strong>
                            <span className="r03-due-person">{nomeProprio(v.nome)}</span>
                            <span className="r03-due-date">
                              {v.data < acertos.hoje && (
                                <span className="badge negative">
                                  <Icone nome="exclamation-circle" />
                                  Vencida
                                </span>
                              )}
                              <time dateTime={v.data}>{dia(v.data)}</time>
                            </span>
                          </span>
                          <span className="r03-due-value">
                            <strong>
                              <span className="money">{moeda(v.valor)}</span>
                            </strong>
                            <span className={`badge ${v.tipo === "pagar" ? "negative" : "positive"}`}>{direcao(v)}</span>
                          </span>
                        </a>
                      </li>
                    ))}
                  </ul>
                ) : (
                  <div className="card empty r094-no-due">
                    <img className="r094-art" src="/ilustracoes/EMPTY-03-sem-vencimentos.webp" alt="" />
                    <div>
                      <strong>Tudo tranquilo neste período.</strong>
                      <p>
                        Nenhuma parcela vencida ou com vencimento até {dia(acertos.ate)}. Para ver outras datas, abra Acertos.
                      </p>
                    </div>
                  </div>
                )}
              </section>

              <section aria-labelledby="meus-acertos">
                <Cabeca id="meus-acertos" titulo="Meus acertos" href="#/acertos" link="Ver Acertos" />
                <dl className="r03-personal-metrics" aria-label="Compromissos pessoais em aberto">
                  <div className="r03-receive">
                    <dt>Tenho a receber</dt>
                    <dd>
                      <span className="money">{moeda(acertos.aReceber)}</span>
                    </dd>
                  </div>
                  <div className="r03-pay">
                    <dt>Tenho a pagar</dt>
                    <dd>
                      <span className="money">{moeda(acertos.aPagar)}</span>
                    </dd>
                  </div>
                </dl>
              </section>

              {temResumo && (
                <>
                  <section className="r03-group-section" aria-labelledby="resumo-dos-grupos">
                    <div className={`r03-section-head r03-group-head${filtro ? " has-selection" : ""}`}>
                      <h2 id="resumo-dos-grupos" tabIndex={-1}>
                        Resumo dos grupos
                      </h2>
                      <label className="r03-scope">
                        <span className="so-leitor">Escolher grupo para o resumo e os relatórios</span>
                        <select value={filtro} onChange={(e) => setFiltro(e.target.value)}>
                          <option value="">Todos os grupos</option>
                          {painel.todosOsGrupos.map((g) => (
                            <option key={g.id} value={g.id}>
                              {titulo(g.nome)}
                            </option>
                          ))}
                        </select>
                      </label>
                    </div>
                    <div className={`r03-group-balance ${saldo < 0 ? "negative" : saldo > 0 ? "positive" : "neutral"}`} aria-label="Saldo dos grupos selecionados" aria-live="polite">
                      <div>
                        <span className="r03-balance-heading">Saldo nos grupos</span>
                        <span className="r03-balance-status">
                          <Icone nome={saldo < 0 ? "arrow-down" : saldo > 0 ? "arrow-up" : "check-lg"} /> {saldo < 0 ? "Saldo devedor" : saldo > 0 ? "Crédito acumulado" : "Saldo zerado"}
                        </span>
                      </div>
                      <strong>
                        <span className="money">{moeda(String(Math.abs(saldo)))}</span>
                      </strong>
                    </div>
                    <dl className="r03-group-metrics" aria-label="Indicadores de grupos">
                      <div>
                        <dt>Pago</dt>
                        <dd>
                          <span className="money">{moeda(painel.pago)}</span>
                        </dd>
                      </div>
                      <div>
                        <dt>Pendente</dt>
                        <dd>
                          <span className="money">{moeda(String(pendente))}</span>
                        </dd>
                      </div>
                      <div>
                        <dt>A receber</dt>
                        <dd>
                          <span className="money">{moeda(String(aReceber))}</span>
                        </dd>
                      </div>
                    </dl>
                  </section>
                  <Relatorios painel={painel} escopo={escopo} />
                </>
              )}
            </>
          )}
        </div>
      </div>
    </main>
  );
}
