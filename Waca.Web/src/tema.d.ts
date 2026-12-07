type EscolhaDeTema = "claro" | "escuro" | "automatico";

/** Definido por /tema.js, carregado antes do aplicativo. */
interface Window {
  wacaTema: { escolha(): EscolhaDeTema; definir(escolha: EscolhaDeTema): void };
}
