import { Icone, IconeAcertos, IconeDoTipo } from "../componentes/Icone";
import { NovaWaquinha } from "../componentes/NovaWaquinha";
import { Recolhivel } from "../componentes/Recolhivel";
import { useEffect, useState } from "react";
import { obterPainel, obterPerfil, urlDaFoto, type GrupoNoPainel, type Painel, type Perfil } from "../api";
import { Cabecalho } from "../componentes/Cabecalho";
import { categoria, IconeDaCategoria } from "../componentes/Categorias";
import { ConvitesRecebidos } from "../componentes/ConvitesRecebidos";
import { dia, moeda, registro, nomeProprio, titulo } from "../componentes/Formato";
import { EvolucaoDoSaldo } from "../componentes/Graficos";
import { ConvitesDeRats, NovoRats, SaldoDoRats } from "../componentes/ListaDeRats";
import { MarcaDoGrupo, SeletorDeGrupo } from "../componentes/SeletorDeGrupo";
import { mensagemDe } from "../mensagens";

const rota = (g: GrupoNoPainel) => (g.tipo === "rats" ? `#/rats/${g.id}` : g.souCriador ? `#/vaquinhas/${g.id}` : `#/participo/${g.id}`);

function situacao(saldo: number) {
  if (saldo > 0) return { classe: "receber", icone: "arrow-up-right", texto: "Meu saldo: crédito acumulado" };
  if (saldo < 0) return { classe: "deve", icone: "arrow-down-right", texto: "Meu saldo: débito acumulado" };
  return { classe: "zerado", icone: "check-lg", texto: "Meu saldo: equilibrado" };
}

/** Dashboard financeiro. Todos os números vêm calculados do servidor. */
export function Inicio({ email }: { email: string }) {
  const [perfil, setPerfil] = useState<Perfil | null>(null);
  const [painel, setPainel] = useState<Painel | null>(null);
  const [filtro, setFiltro] = useState("");
  const [erro, setErro] = useState<string | null>(null);
  const [versao, setVersao] = useState(0);
  const [criando, setCriando] = useState<"waquinha" | "rats" | null>(null);
  // Endereço novo a cada visita, para uma foto trocada aparecer na hora.
  const [versaoDaFoto] = useState(() => Date.now());

  useEffect(() => {
    obterPerfil()
      .then(setPerfil)
      .catch((f) => setErro(mensagemDe(f)));
  }, []);

  useEffect(() => {
    let atual = true;
    setErro(null);
    obterPainel(filtro)
      .then((p) => atual && setPainel(p))
      .catch((f) => atual && setErro(mensagemDe(f)));
    return () => {
      atual = false;
    };
  }, [filtro, versao]);

  // Apelido escolhido aparece inteiro; igual ao nome completo (o preenchimento inicial), a saudação usa o primeiro nome.
  const nome = perfil?.apelido && perfil.apelido !== perfil.nome ? perfil.apelido : perfil?.nome?.split(" ")[0];
  const saldo = Number(painel?.saldo ?? 0);
  const s = situacao(saldo);
  const totalGasto = painel?.categorias.reduce((soma, c) => soma + Number(c.valor), 0) ?? 0;

  return (
    <main className="pagina">
      <Cabecalho />

      <section className="boas-vindas">
        <div className="boas-vindas-topo">
          {perfil?.temFoto ? (
            <img className="avatar" src={urlDaFoto(versaoDaFoto)} alt="Sua foto de perfil" />
          ) : (
            <span className="avatar avatar-branco" aria-hidden="true">
              {(nome ?? email).charAt(0).toUpperCase()}
            </span>
          )}
          <div>
            <span>Olá{nome ? `, ${nomeProprio(nome)}` : ""}!</span>
            <h1>Qual é o próximo plano?</h1>
          </div>
        </div>
        {perfil && !perfil.nome && <a href="#/perfil">Complete seu perfil</a>}
      </section>

      <div className="atalhos">
        <button type="button" className="atalho waquinha" onClick={() => setCriando("waquinha")}>
          <IconeDoTipo tipo="waquinha" />
          <strong>Waquinha</strong>
          <small>Criar grupo</small>
        </button>
        <button type="button" className="atalho rats" onClick={() => setCriando("rats")}>
          <IconeDoTipo tipo="rats" />
          <strong>Rats</strong>
          <small>Criar grupo</small>
        </button>
        <a className="atalho" href="#/acertos">
          <IconeAcertos />
          <strong>Acertos</strong>
          <small>Consultar</small>
        </a>
      </div>
      <NovaWaquinha aberto={criando === "waquinha"} aoFechar={() => setCriando(null)} />
      <NovoRats aberto={criando === "rats"} aoFechar={() => setCriando(null)} />

      {painel && (
        <section className={`cartao-saldo compacto ${s.classe}`} aria-label="Saldo consolidado" aria-live="polite">
          <p className="saldo-titulo">
            <span className="saldo-icone"><Icone nome={s.icone} /></span> {s.texto}
          </p>
          <p className="saldo-valor">{moeda(String(Math.abs(saldo)))}</p>
          <details className="saldo-explicacao">
            <summary aria-label="Como este saldo é calculado">
              <Icone nome="chevron-down" />
            </summary>
            <p className="saldo-detalhe">Resultado dos seus créditos e débitos. Um valor em crédito não é transferido automaticamente para a sua conta.</p>
          </details>
        </section>
      )}

      {erro && (
        <div role="alert">
          <p className="erro">{erro}</p>
          <button className="secundario" onClick={() => setVersao((v) => v + 1)}>
            Tentar de novo
          </button>
        </div>
      )}

      <ConvitesRecebidos aoMudar={() => setVersao((v) => v + 1)} />
      <ConvitesDeRats aoMudar={() => setVersao((v) => v + 1)} />

      {!painel ? (
        !erro && (
          <p className="apoio" aria-busy="true">
            Carregando…
          </p>
        )
      ) : painel.todosOsGrupos.length === 0 && painel.origens.every((o) => Number(o.aReceber) === 0 && Number(o.aPagar) === 0) ? (
        <p className="vazio secao">
          Você ainda não tem Waquinhas, Rats ou Acertos em aberto. <a href="#/waquinhas">Começar</a>
        </p>
      ) : (
        <>
          <section className="indicadores" aria-label="Pago, pendente e a receber">
            {[
              { classe: "um", icone: "check-lg", titulo: "Pago", valor: painel.pago },
              { classe: "dois", icone: "hourglass-split", titulo: "Pendente", valor: painel.aPagar },
              { classe: "tres", icone: "arrow-up-right", titulo: "A receber", valor: painel.aReceber },
            ].map((i) => (
              <div key={i.titulo} className={`indicador ${i.classe}`}>
                <span className="indicador-icone"><Icone nome={i.icone} /></span>
                <span>{i.titulo}</span>
                <strong>{moeda(i.valor)}</strong>
              </div>
            ))}
          </section>

          {painel.todosOsGrupos.length > 0 && <SeletorDeGrupo grupos={painel.todosOsGrupos} valor={filtro} aoMudar={setFiltro} />}


          {painel.grupos.length > 0 && (
          <section className="secao" aria-labelledby="ativas">
            <h2 id="ativas">Meus planos</h2>
            <ul className="grade-grupos">
              {painel.grupos.map((g) => (
                <li key={g.id}>
                  <a className="cartao-grupo" href={rota(g)}>
                    <div className="cartao-topo">
                      <MarcaDoGrupo grupo={g} />
                      <div>
                        <strong>{titulo(g.nome)}</strong>
                        <SaldoDoRats saldo={g.saldo} />
                      </div>
                      <Icone nome="chevron-right" />
                    </div>
                  </a>
                </li>
              ))}
            </ul>
            <a className="ver-todas" href="#/waquinhas">
              <Icone nome="collection" />
              <span>Ver todas, inclusive as que você organiza</span>
              <Icone nome="arrow-right" />
            </a>
          </section>
          )}
          <Recolhivel titulo="Relatórios" icone="bar-chart">
          <section className="secao" aria-labelledby="categorias">
            <h2 id="categorias">Gastos por categoria</h2>
            {painel.categorias.length === 0 ? (
              <p className="vazio">Nenhum gasto registrado.</p>
            ) : (
              <ul className="grade-gastos">
                {painel.categorias.map((c) => (
                  <li key={c.categoria}>
                    <IconeDaCategoria codigo={c.categoria} />
                    <span>{categoria(c.categoria).nome}</span>
                    <strong>{moeda(c.valor)}</strong>
                    <span className="trilho" aria-hidden="true">
                      <span style={{ width: `${(Number(c.valor) / totalGasto) * 100}%` }} />
                    </span>
                    <small>{Math.round((Number(c.valor) / totalGasto) * 100)}%</small>
                  </li>
                ))}
              </ul>
            )}
          </section>

          {painel.principaisGastos.length > 0 && (
            <section className="secao bloco" aria-labelledby="principais">
              <h2 id="principais">Maiores gastos</h2>
              <ul className="extrato">
                {painel.principaisGastos.map((g, i) => (
                  <li key={i}>
                    <IconeDaCategoria codigo={g.categoria} />
                    <span>
                      {g.descricao}
                      <span className="apoio">{g.grupo} · {dia(g.data)}</span>
                    </span>
                    <strong>{moeda(g.valor)}</strong>
                  </li>
                ))}
              </ul>
            </section>
          )}

          {painel.evolucao.length > 0 && (
            <section className="secao bloco" aria-labelledby="evolucao">
              <h2 id="evolucao">Evolução do saldo</h2>
              <EvolucaoDoSaldo pontos={painel.evolucao} />
            </section>
          )}

          {painel.movimentos.length > 0 && (
            <section className="secao bloco" aria-labelledby="movimentos">
              <h2 id="movimentos">Movimentações</h2>
              <ul className="extrato">
                {painel.movimentos.slice(0, 6).map((m, i) => (
                  <li key={i}>
                    <span>
                      {m.descricao}
                      <span className="apoio">{m.grupo} · {registro(m.quando)}</span>
                    </span>
                    <strong className={Number(m.efeito) < 0 ? "devendo" : "em-dia"}>
                      {Number(m.efeito) > 0 ? "+" : "−"}
                      {moeda(String(Math.abs(Number(m.efeito))))}
                    </strong>
                  </li>
                ))}
              </ul>
            </section>
          )}
          </Recolhivel>
        </>
      )}
    </main>
  );
}
