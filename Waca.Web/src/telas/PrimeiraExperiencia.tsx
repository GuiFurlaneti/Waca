import { useEffect, useRef } from "react";
import type { EstadoDoPrimeiroAcesso } from "../api";
import { Ilustracao, ListaDeModos } from "../componentes/Modos";

/** Primeira entrada de uma conta vazia: boas-vindas e escolha do primeiro plano. */
export function PrimeiraExperiencia({
  passo,
  aoMudarPasso,
  aoEncerrar,
}: {
  passo: "boas-vindas" | "escolha";
  aoMudarPasso: (passo: "boas-vindas" | "escolha") => void;
  aoEncerrar: (estado: Exclude<EstadoDoPrimeiroAcesso, "em_andamento">, destino: string) => void;
}) {
  const titulo = useRef<HTMLHeadingElement>(null);
  useEffect(() => {
    window.scrollTo(0, 0);
    titulo.current?.focus({ preventScroll: true });
  }, [passo]);

  return (
    <main className="pagina primeira">
      <header className="topo">
        <span className="marca">
          <img src="/marca/waca.png" alt="Waca" width={188} height={64} />
        </span>
      </header>
      {passo === "boas-vindas" ? (
        <section className="boas-vindas-conta entra" aria-labelledby="primeira-titulo">
          <div className="familia">
            <Ilustracao nome="CHAR-04-familia-waca" largura={640} altura={351} />
          </div>
          <div className="introducao">
            <h1 id="primeira-titulo" ref={titulo} tabIndex={-1}>
              Mais momentos, <br />
              menos contas.
            </h1>
            <p>Organize o dinheiro entre amigos e aproveite o que realmente importa.</p>
            <button type="button" className="principal" onClick={() => aoMudarPasso("escolha")}>
              Vamos começar
            </button>
            <button type="button" className="discreto bloco" onClick={() => aoEncerrar("ignorado", "#/")}>
              Pular
            </button>
          </div>
        </section>
      ) : (
        <section className="escolha-de-modo entra" aria-labelledby="primeira-titulo">
          <header>
            <h1 id="primeira-titulo" ref={titulo} tabIndex={-1}>
              Qual é o próximo plano?
            </h1>
            <p>Juntar, dividir e acertar.</p>
          </header>
          <ListaDeModos aoEscolher={(destino) => aoEncerrar("concluido", destino)} />
          <div className="escolha-rodape">
            <button type="button" className="secundario" onClick={() => aoEncerrar("ignorado", "#/")}>
              Só quero explorar
            </button>
            <button type="button" className="discreto" onClick={() => aoMudarPasso("boas-vindas")}>
              Voltar às boas-vindas
            </button>
          </div>
        </section>
      )}
    </main>
  );
}
