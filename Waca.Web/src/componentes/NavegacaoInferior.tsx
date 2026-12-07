import { Icone, IconeAcertos } from "./Icone";

export type Secao = "inicio" | "waquinhas" | "acertos" | "perfil";

const ITENS: { secao: Secao; href: string; texto: string; icone?: string }[] = [
  { secao: "inicio", href: "#/", texto: "Início", icone: "house" },
  { secao: "waquinhas", href: "#/waquinhas", texto: "Grupos", icone: "people" },
  { secao: "acertos", href: "#/acertos", texto: "Acertos" },
  { secao: "perfil", href: "#/perfil", texto: "Perfil", icone: "person" },
];

/** Barra fixa inferior. A seção atual é marcada por cor, peso e `aria-current`. */
export function NavegacaoInferior({ atual }: { atual: Secao }) {
  return (
    <nav className="navegacao" aria-label="Seções">
      {ITENS.map((i) => (
        <a key={i.secao} href={i.href} aria-current={atual === i.secao ? "page" : undefined}>
          <span>{i.icone ? <Icone nome={i.icone} /> : <IconeAcertos />}</span>
          <span>{i.texto}</span>
        </a>
      ))}
    </nav>
  );
}
