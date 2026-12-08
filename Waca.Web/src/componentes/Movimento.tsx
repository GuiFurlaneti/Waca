import { useEffect, useState } from "react";

/**
 * Último valor mostrado de cada indicador, enquanto o app está aberto. Serve só para o movimento: quem reabre uma tela
 * depois de uma gravação vê a barra sair do valor anterior e o número que mudou entrar de leve.
 */
const ultimos = new Map<string, string | number>();

/** Verdadeiro quando o indicador já tinha sido mostrado com outro valor. */
export function useMudou(chave: string, valor: string | number): boolean {
  const [estado] = useState(() => ({ chave, valor: ultimos.get(chave) ?? valor, mudou: false }));
  if (estado.chave !== chave) Object.assign(estado, { chave, valor: ultimos.get(chave) ?? valor, mudou: false });
  // Texto vazio é "ainda carregando": não conta como mudança nem apaga o que se sabia.
  if (valor !== "" && estado.valor !== valor) Object.assign(estado, { valor, mudou: estado.valor !== "" });
  useEffect(() => {
    if (valor !== "") ultimos.set(chave, valor);
  }, [chave, valor]);
  return estado.mudou;
}

export function Valor({ chave, texto }: { chave: string; texto: string }) {
  return (
    <span key={texto} className={useMudou(chave, texto) ? "valor-novo" : undefined}>
      {texto}
    </span>
  );
}

/** Barra de progresso nativa que parte do último valor mostrado e vai até o atual. */
export function Barra({ chave, valor, rotulo, className }: { chave: string; valor: number; rotulo: string; className?: string }) {
  const [mostrado, setMostrado] = useState(() => (ultimos.get(chave) as number | undefined) ?? valor);
  useEffect(() => {
    ultimos.set(chave, valor);
    // Um quadro de intervalo para o navegador desenhar o ponto de partida.
    const quadro = window.setTimeout(() => setMostrado(valor), 30);
    return () => window.clearTimeout(quadro);
  }, [chave, valor]);
  return <progress className={className} max={100} value={mostrado} aria-label={rotulo} />;
}

/** De onde a pessoa abriu uma parcela, para destacá-la e saber para onde voltar. */
export type Origem = "Início" | "Notificações";

export const marcarOrigem = (origem: Origem) => window.sessionStorage.setItem("waca:veio-de", origem);

export function consumirOrigem(): Origem | null {
  const origem = window.sessionStorage.getItem("waca:veio-de") as Origem | null;
  window.sessionStorage.removeItem("waca:veio-de");
  return origem;
}
