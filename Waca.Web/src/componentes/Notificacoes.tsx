import { useDevolverFoco } from "./Foco";
import { useCallback, useEffect, useRef, useState } from "react";
import { marcarAvisoLido, obterAvisos, obterPreferenciasDeAvisos, salvarPreferenciasDeAvisos, type Aviso, type CentralDeAvisos, type TipoDeAviso } from "../api";
import { mensagemDe } from "../mensagens";
import { Icone, IconeAcertos, IconeDoTipo } from "./Icone";
import { marcarOrigem, useMudou } from "./Movimento";

const MODOS: Record<Aviso["modo"], string> = { acertos: "Acertos", waquinha: "Vaquinha", rats: "Rateio" };
const CATEGORIAS: Record<Aviso["categoria"], string> = { lembretes: "Lembretes", grupos: "Atividades dos grupos", pagamentos: "Pagamentos", conquistas: "Conquistas" };

type Filtro = "todas" | "nao_lidas";

/** Filtro e posição de quem saiu da central por um aviso, para "Voltar às notificações" no destino. */
let retorno: { filtro: Filtro; posicao: number } | null = null;

const quando = (iso: string) => {
  const d = new Date(iso);
  return `${d.toLocaleDateString("pt-BR", { day: "2-digit", month: "2-digit" })} · ${d.toLocaleTimeString("pt-BR", { hour: "2-digit", minute: "2-digit" })}`;
};

/** Sino do topo, com a contagem de não lidas, e a central que ele abre. */
export function Sino() {
  const [central, setCentral] = useState<CentralDeAvisos | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [aberta, setAberta] = useState<{ filtro: Filtro; posicao: number } | null>(null);
  const [voltar] = useState(() => retorno);

  const carregar = useCallback(() => {
    setErro(null);
    return obterAvisos()
      .then(setCentral)
      .catch((f) => setErro(mensagemDe(f)));
  }, []);

  useEffect(() => {
    retorno = null;
    void carregar();
  }, [carregar]);

  const naoLidas = central?.naoLidas ?? 0;
  // Um realce só quando o número muda, não a cada tela.
  const contagemMudou = useMudou("sino", central ? naoLidas : "");
  const abrir = (estado: { filtro: Filtro; posicao: number }) => {
    setAberta(estado);
    void carregar();
  };

  return (
    <>
      <button
        type="button"
        className="sino"
        aria-haspopup="dialog"
        aria-label={naoLidas ? `Notificações, ${naoLidas} ${naoLidas === 1 ? "não lida" : "não lidas"}` : "Notificações"}
        onClick={() => abrir({ filtro: "todas", posicao: 0 })}
      >
        <Icone nome="bell" />
        {naoLidas > 0 && (
          <span key={naoLidas} className={contagemMudou ? "sino-contagem realce" : "sino-contagem"} aria-hidden="true">
            {naoLidas > 99 ? "99+" : naoLidas}
          </span>
        )}
      </button>
      {voltar && (
        <button type="button" className="discreto voltar-aos-avisos" onClick={() => abrir(voltar)}>
          <Icone nome="arrow-left" /> Voltar às notificações
        </button>
      )}
      {aberta && <CentralDeNotificacoes inicial={aberta} central={central} erro={erro} recarregar={carregar} mudar={setCentral} aoFechar={() => setAberta(null)} />}
    </>
  );
}

function CentralDeNotificacoes({
  inicial,
  central,
  erro,
  recarregar,
  mudar,
  aoFechar,
}: {
  inicial: { filtro: Filtro; posicao: number };
  central: CentralDeAvisos | null;
  erro: string | null;
  recarregar: () => Promise<void>;
  mudar: (c: CentralDeAvisos) => void;
  aoFechar: () => void;
}) {
  const dialogo = useRef<HTMLDialogElement>(null);
  const lista = useRef<HTMLDivElement>(null);
  const [filtro, setFiltro] = useState<Filtro>(inicial.filtro);
  const [falha, setFalha] = useState<string | null>(null);
  const restaurada = useRef(false);

  useDevolverFoco();
  useEffect(() => {
    if (!dialogo.current?.open) dialogo.current?.showModal();
  }, []);
  useEffect(() => {
    if (restaurada.current || !central || !lista.current) return;
    restaurada.current = true;
    lista.current.scrollTop = inicial.posicao;
  }, [central, inicial.posicao]);

  // A tela muda na hora; se o servidor recusar, a lista volta ao que está gravado.
  function ler(id?: string) {
    if (!central) return;
    const itens = central.itens.map((a) => (!id || a.id === id ? { ...a, lido: true } : a));
    const naoLidas = id ? Math.max(0, central.naoLidas - (central.itens.some((a) => a.id === id && !a.lido) ? 1 : 0)) : 0;
    mudar({ itens, naoLidas });
    setFalha(null);
    marcarAvisoLido(id).catch((f) => {
      setFalha(mensagemDe(f));
      void recarregar();
    });
  }

  function visitar(aviso: Aviso) {
    retorno = { filtro, posicao: lista.current?.scrollTop ?? 0 };
    if (!aviso.lido) ler(aviso.id);
    aoFechar();
    if (aviso.destino.startsWith("#/acertos/")) marcarOrigem("Notificações");
    window.location.hash = aviso.destino;
  }

  const visiveis = central?.itens.filter((a) => filtro === "todas" || !a.lido) ?? [];
  const naoLidas = central?.naoLidas ?? 0;

  return (
    <dialog ref={dialogo} className="central" onClose={aoFechar} aria-labelledby="titulo-dos-avisos">
      <header className="central-topo">
        <div>
          <h2 id="titulo-dos-avisos">Notificações</h2>
          <p role="status">
            {naoLidas} {naoLidas === 1 ? "não lida" : "não lidas"}
          </p>
        </div>
        <button type="button" className="fechar-central" onClick={aoFechar} aria-label="Fechar notificações">
          <Icone nome="x-lg" />
        </button>
      </header>
      <div className="central-filtros">
        <div role="group" aria-label="Filtrar notificações">
          <button type="button" aria-pressed={filtro === "todas"} onClick={() => setFiltro("todas")}>
            Todas
          </button>
          <button type="button" aria-pressed={filtro === "nao_lidas"} onClick={() => setFiltro("nao_lidas")}>
            Não lidas
          </button>
        </div>
        <button type="button" className="discreto" disabled={!naoLidas} onClick={() => ler()}>
          Marcar todas como lidas
        </button>
      </div>
      <div className="central-lista" ref={lista}>
        {(erro || falha) && (
          <p className="erro" role="alert">
            {erro ?? falha}{" "}
            <button type="button" className="discreto" onClick={() => void recarregar()}>
              Tentar de novo
            </button>
          </p>
        )}
        {!central && !erro && <p className="apoio">Carregando…</p>}
        {visiveis.length > 0 && (
          <ul key={filtro}>
            {visiveis.map((a) => (
              <li key={a.id} className={a.lido ? "aviso" : "aviso nao-lido"}>
                <span className="aviso-icone">{a.modo === "acertos" ? <IconeAcertos /> : <IconeDoTipo tipo={a.modo} />}</span>
                <div>
                  <div className="aviso-meta">
                    <span>
                      {MODOS[a.modo]} · {CATEGORIAS[a.categoria]}
                    </span>
                    <time dateTime={a.criadoEm}>{quando(a.criadoEm)}</time>
                  </div>
                  <button type="button" className="aviso-titulo" onClick={() => visitar(a)}>
                    {a.titulo}
                    <Icone nome="chevron-right" />
                  </button>
                  <p>{a.descricao}</p>
                  <div className="aviso-estado">
                    <span className="aviso-leitura">{a.lido ? "Lida" : "Não lida"}</span>
                    {a.situacao && <span className="aviso-situacao">Situação atual · {a.situacao}</span>}
                    {!a.lido && (
                      <button type="button" className="discreto" aria-label={`Marcar como lida a notificação ${a.titulo}`} onClick={() => ler(a.id)}>
                        Marcar como lida
                      </button>
                    )}
                  </div>
                </div>
              </li>
            ))}
          </ul>
        )}
        {central && visiveis.length === 0 && (
          <div className="central-vazia">
            <span aria-hidden="true">
              <Icone nome="bell" />
            </span>
            <strong>{central.itens.length ? "Você leu todas as notificações." : "Nenhuma notificação por enquanto."}</strong>
            <p>{central.itens.length ? "Os avisos que você já leu continuam em Todas." : "Aqui aparecem os lembretes e as novidades dos seus planos."}</p>
            {central.itens.length > 0 && (
              <button type="button" className="secundario" onClick={() => setFiltro("todas")}>
                Ver todas
              </button>
            )}
          </div>
        )}
      </div>
      <footer className="central-rodape">
        <button
          type="button"
          className="discreto"
          onClick={() => {
            aoFechar();
            window.location.hash = "#/perfil/notificacoes";
          }}
        >
          Preferências de avisos
        </button>
      </footer>
    </dialog>
  );
}

const TIPOS: { tipo: TipoDeAviso; texto: string }[] = [
  { tipo: "antes", texto: "Três dias antes do vencimento" },
  { tipo: "no_dia", texto: "No dia do vencimento" },
  { tipo: "depois", texto: "Três dias depois, se estiver em aberto" },
  { tipo: "grupos", texto: "Atividades dos grupos" },
  { tipo: "pagamentos", texto: "Atualizações de pagamentos" },
  { tipo: "conquistas", texto: "Celebrações na central" },
];

/** Seção "Notificações" do Perfil: cada chave vale assim que é tocada. */
export function PreferenciasDeAvisos({ aberta }: { aberta?: boolean }) {
  const [desligadas, setDesligadas] = useState<TipoDeAviso[] | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const caixa = useRef<HTMLDetailsElement>(null);

  useEffect(() => {
    obterPreferenciasDeAvisos()
      .then(setDesligadas)
      .catch((f) => setErro(mensagemDe(f)));
  }, []);
  useEffect(() => {
    if (!aberta || !caixa.current) return;
    caixa.current.open = true;
    caixa.current.scrollIntoView({ block: "start" });
  }, [aberta, desligadas]);

  function alternar(tipo: TipoDeAviso, ligado: boolean) {
    if (!desligadas) return;
    const anteriores = desligadas;
    const novas = ligado ? desligadas.filter((d) => d !== tipo) : [...desligadas, tipo];
    setDesligadas(novas);
    setErro(null);
    salvarPreferenciasDeAvisos(novas).catch((f) => {
      setDesligadas(anteriores);
      setErro(mensagemDe(f));
    });
  }

  return (
    <details className="preferencias-de-avisos" ref={caixa}>
      <summary>
        <Icone nome="bell" />
        <span>
          <strong>Notificações</strong>
          <small>Lembretes e novidades dentro do Waca</small>
        </span>
        <Icone nome="chevron-right" />
      </summary>
      <fieldset>
        <legend>Dentro do Waca</legend>
        {TIPOS.map((t) => (
          <label key={t.tipo} className="chave">
            <strong>{t.texto}</strong>
            <input type="checkbox" role="switch" disabled={!desligadas} checked={!!desligadas && !desligadas.includes(t.tipo)} onChange={(e) => alternar(t.tipo, e.target.checked)} />
          </label>
        ))}
      </fieldset>
      <p className="apoio">O Waca ainda não envia avisos ao celular: eles aparecem aqui quando você abre o app.</p>
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
    </details>
  );
}
