import { Icone } from "./Icone";
export type Secao = "inicio" | "waquinhas" | "perfil";

const ITENS: { secao: Secao; href: string; texto: string; icone: string }[] = [
  { secao: "inicio", href: "#/", texto: "Home", icone: "house" },
  { secao: "waquinhas", href: "#/waquinhas", texto: "Waquinhas", icone: "people" },
  { secao: "perfil", href: "#/perfil", texto: "Meu Perfil", icone: "person" },
];

/** Barra fixa inferior. A seção atual é marcada por cor, peso e `aria-current`. */
export function NavegacaoInferior({ atual }: { atual: Secao }) {
  return (
    <nav className="navegacao" aria-label="Seções">
      {ITENS.map((i) => (
        <a key={i.secao} href={i.href} aria-current={atual === i.secao ? "page" : undefined}>
          <Icone nome={i.icone} />
          <span>{i.texto}</span>
        </a>
      ))}
    </nav>
  );
}
