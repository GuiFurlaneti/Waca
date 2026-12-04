import { Icone } from "./Icone";

/** Navegação entre páginas calculadas pelo servidor. */
export function Paginacao({ pagina, totalDePaginas, total, aoMudar }: { pagina: number; totalDePaginas: number; total: number; aoMudar: (pagina: number) => void }) {
  if (totalDePaginas <= 1 && pagina === 1) return null;
  return (
    <nav className="paginacao" aria-label="Páginas">
      <button type="button" disabled={pagina <= 1} onClick={() => aoMudar(pagina - 1)} aria-label="Página anterior">
        <Icone nome="chevron-left" />
      </button>
      <span className="apoio">
        Página {pagina} de {totalDePaginas} · {total} no total
      </span>
      <button type="button" disabled={pagina >= totalDePaginas} onClick={() => aoMudar(pagina + 1)} aria-label="Próxima página">
        <Icone nome="chevron-right" />
      </button>
    </nav>
  );
}
