import { Icone } from "./Icone";
/** Categorias fixas. O código é o que o servidor grava; nome e ícone são os mesmos em todas as telas. */
export const CATEGORIAS = [
  { codigo: "alimento", nome: "Alimento", icone: "egg-fried" },
  { codigo: "bebida", nome: "Bebida", icone: "cup-straw" },
  { codigo: "lazer", nome: "Lazer", icone: "controller" },
  { codigo: "transporte", nome: "Transporte", icone: "car-front" },
  { codigo: "esportes", nome: "Esportes", icone: "dribbble" },
  // Narguilé: fornilho, haste, vaso de água, mangueira com piteira.
  { codigo: "narguile", nome: "Narguilé", icone: "", caminho: "M7 3h6l-1 2H8ZM10 5v8M8 8h4M10 13c-3 1-4 3-4 5a3 3 0 0 0 3 3h2a3 3 0 0 0 3-3c0-2-1-4-4-5ZM6.500 17h7M10 10c4 0 3 6 7 5 2-.500 2-3 2-6M18 9h2V6h-2Z" },
  { codigo: "outros", nome: "Outros", icone: "three-dots" },
] as const;

export const codigosDeCategoria = CATEGORIAS.map((c) => c.codigo as string);
export const categoria = (codigo: string | null | undefined) => CATEGORIAS.find((c) => c.codigo === codigo) ?? CATEGORIAS[CATEGORIAS.length - 1]!;

export function IconeDaCategoria({ codigo }: { codigo: string | null | undefined }) {
  const c = categoria(codigo);
  return (
    <span className={`icone-categoria cat-${c.codigo}`} role="img" aria-label={c.nome} title={c.nome}>
      {c.codigo === "narguile" ? (
        <svg viewBox="0 0 24 24" aria-hidden="true">
          <path d={c.caminho} />
        </svg>
      ) : (
        <Icone nome={c.icone} />
      )}
    </span>
  );
}

export function SeletorDeCategoria({ valor, aoMudar }: { valor: string; aoMudar: (codigo: string) => void }) {
  return (
    <fieldset>
      <legend>Categoria</legend>
      <div className="grade-categorias">
        {CATEGORIAS.map((c) => (
          <label key={c.codigo} className={valor === c.codigo ? "categoria marcada" : "categoria"}>
            <input type="radio" className="so-leitor" name="categoria" checked={valor === c.codigo} onChange={() => aoMudar(c.codigo)} />
            <IconeDaCategoria codigo={c.codigo} />
            <span>{c.nome}</span>
          </label>
        ))}
      </div>
    </fieldset>
  );
}
