import { useId } from "react";
import { Icone } from "./Icone";

type Categoria = { codigo: string; nome: string; icone?: string; caminho?: string };

/**
 * Categorias fixas, na ordem em que aparecem. O código é o que o servidor grava; nome e ícone são os mesmos em todas as
 * telas. `icone` é do Bootstrap Icons; `caminho` é um desenho próprio (24×24, só traço) para o que ele não tem.
 * Para criar outra: acrescente aqui, no grupo certo, e em CategoriaDePagamento no servidor.
 */
const GRUPOS: { nome: string; itens: Categoria[] }[] = [
  {
    nome: "Comida e bebida",
    itens: [
      { codigo: "alimento", nome: "Alimentação", icone: "fork-knife" },
      { codigo: "bebida", nome: "Bebidas", icone: "cup-straw" },
      { codigo: "mercado", nome: "Mercado", icone: "cart3" },
      { codigo: "restaurante", nome: "Restaurante", caminho: "M12 3a9 9 0 1 0 0 18 9 9 0 1 0 0-18ZM12 7.5a4.5 4.5 0 1 0 0 9 4.5 4.5 0 1 0 0-9Z" },
    ],
  },
  {
    nome: "Lazer e viagem",
    itens: [
      { codigo: "lazer", nome: "Lazer", caminho: "M4 20l4.5-11 6.5 6.5ZM13 8c1-2 0-3 1-5M16 11c2-1 3 0 5-1M18 5l1-1M20 15h.01M10 4h.01M16 6l-1 1" },
      { codigo: "viagem", nome: "Viagem", icone: "suitcase2" },
      { codigo: "hospedagem", nome: "Hospedagem", caminho: "M3 6v13M3 15h18v4M21 15v-3a3 3 0 0 0-3-3h-7v6M7 9.5a1.75 1.75 0 1 0 0 3.5 1.75 1.75 0 1 0 0-3.5Z" },
      // Narguilé: fornilho, haste, vaso de água, mangueira com piteira.
      { codigo: "narguile", nome: "Narguilé", caminho: "M7 3h6l-1 2H8ZM10 5v8M8 8h4M10 13c-3 1-4 3-4 5a3 3 0 0 0 3 3h2a3 3 0 0 0 3-3c0-2-1-4-4-5ZM6.500 17h7M10 10c4 0 3 6 7 5 2-.500 2-3 2-6M18 9h2V6h-2Z" },
    ],
  },
  {
    nome: "Esporte e saúde",
    itens: [
      { codigo: "esportes", nome: "Esportes", icone: "dribbble" },
      { codigo: "academia", nome: "Academia", caminho: "M6.5 7v10M3.5 9v6M17.5 7v10M20.5 9v6M6.5 12h11" },
      { codigo: "saude", nome: "Saúde", caminho: "M9 3h6v6h6v6h-6v6H9v-6H3V9h6Z" },
      { codigo: "farmacia", nome: "Farmácia", icone: "capsule" },
    ],
  },
  {
    nome: "Transporte",
    itens: [
      { codigo: "transporte", nome: "Transporte", icone: "car-front" },
      { codigo: "combustivel", nome: "Combustível", icone: "fuel-pump" },
    ],
  },
  {
    nome: "Casa e contas",
    itens: [
      { codigo: "moradia", nome: "Moradia", icone: "house" },
      { codigo: "contas", nome: "Contas", icone: "receipt" },
      { codigo: "servicos", nome: "Serviços", icone: "tools" },
    ],
  },
  {
    nome: "Compras e pessoal",
    itens: [
      { codigo: "compras", nome: "Compras", icone: "bag" },
      { codigo: "vestuario", nome: "Vestuário", caminho: "M8 3L3 6l2 5 2-1v11h10V10l2 1 2-5-5-3c-.5 1.5-2 2.5-4 2.5S8.5 4.5 8 3Z" },
      { codigo: "tecnologia", nome: "Tecnologia", icone: "pc-display" },
      { codigo: "educacao", nome: "Educação", icone: "book" },
      { codigo: "pets", nome: "Pets", caminho: "M12 12c-3 0-5.5 3.5-5.5 5.5 0 1.5 1.2 2.5 2.7 2.5 1 0 1.8-.7 2.8-.7s1.8.7 2.8.7c1.5 0 2.7-1 2.7-2.5 0-2-2.5-5.5-5.5-5.5ZM5 9a1.5 2 0 1 0 .01 0ZM9 4.5a1.5 2 0 1 0 .01 0ZM15 4.5a1.5 2 0 1 0 .01 0ZM19 9a1.5 2 0 1 0 .01 0Z" },
      { codigo: "presentes", nome: "Presentes", icone: "gift" },
    ],
  },
  { nome: "Outros", itens: [{ codigo: "outros", nome: "Outros", icone: "three-dots" }] },
];

export const CATEGORIAS: Categoria[] = GRUPOS.flatMap((g) => g.itens);

export const codigosDeCategoria = CATEGORIAS.map((c) => c.codigo);
export const categoria = (codigo: string | null | undefined) => CATEGORIAS.find((c) => c.codigo === codigo) ?? CATEGORIAS[CATEGORIAS.length - 1]!;

export function IconeDaCategoria({ codigo }: { codigo: string | null | undefined }) {
  const c = categoria(codigo);
  return (
    <span className="icone-categoria" role="img" aria-label={c.nome} title={c.nome}>
      {c.caminho ? (
        <svg viewBox="0 0 24 24" aria-hidden="true">
          <path d={c.caminho} />
        </svg>
      ) : (
        <Icone nome={c.icone!} />
      )}
    </span>
  );
}

/** `compacto` troca a grade por uma lista de escolha, para não empurrar o restante do formulário. */
export function SeletorDeCategoria({ valor, aoMudar, compacto }: { valor: string; aoMudar: (codigo: string) => void; compacto?: boolean }) {
  const nome = useId();
  if (compacto)
    return (
      <>
        <label htmlFor={nome}>Categoria</label>
        <div className="categoria-compacta">
          {valor && <IconeDaCategoria codigo={valor} />}
          <select id={nome} value={valor} onChange={(e) => aoMudar(e.target.value)}>
            <option value="" disabled>
              Escolher categoria
            </option>
            {GRUPOS.map((g) => (
              <optgroup key={g.nome} label={g.nome}>
                {g.itens.map((c) => (
                  <option key={c.codigo} value={c.codigo}>
                    {c.nome}
                  </option>
                ))}
              </optgroup>
            ))}
          </select>
        </div>
      </>
    );
  return (
    <fieldset>
      <legend>Categoria</legend>
      <div className="lista-categorias">
        {GRUPOS.map((g) => (
          <div key={g.nome} role="group" aria-label={g.nome}>
            <p className="apoio grupo-categorias" aria-hidden="true">
              {g.nome}
            </p>
            <div className="grade-categorias">
              {g.itens.map((c) => (
                <label key={c.codigo} className={valor === c.codigo ? "categoria marcada" : "categoria"}>
                  <input type="radio" className="so-leitor" name={nome} checked={valor === c.codigo} onChange={() => aoMudar(c.codigo)} />
                  <IconeDaCategoria codigo={c.codigo} />
                  <span>{c.nome}</span>
                </label>
              ))}
            </div>
          </div>
        ))}
      </div>
    </fieldset>
  );
}
