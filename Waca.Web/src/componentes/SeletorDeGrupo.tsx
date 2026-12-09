import { Icone, IconeDoTipo } from "./Icone";
import { useEffect, useRef, useState } from "react";
import { urlDaImagemDoGrupo, type GrupoNoPainel } from "../api";
import { titulo } from "./Formato";

/** Capa do grupo; sem imagem cadastrada (ou se ela falhar), o ícone do tipo. */
export function MarcaDoGrupo({ grupo }: { grupo: GrupoNoPainel | null }) {
  const [semImagem, setSemImagem] = useState(false);
  useEffect(() => setSemImagem(false), [grupo?.id]);
  if (grupo && !semImagem)
    return <img className="miniatura pequena" src={urlDaImagemDoGrupo(grupo.tipo, grupo.id)} alt="" onError={() => setSemImagem(true)} />;
  return (
    <span className="miniatura pequena vazio-avatar" aria-hidden="true">
      {grupo ? <IconeDoTipo tipo={grupo.tipo} /> : <Icone nome="grid" />}
    </span>
  );
}

/** Filtro de grupo da Home: lista suspensa com imagem, nome, tipo e a opção atual marcada. */
export function SeletorDeGrupo({ grupos, valor, aoMudar }: { grupos: GrupoNoPainel[]; valor: string; aoMudar: (id: string) => void }) {
  const [aberto, setAberto] = useState(false);
  const caixa = useRef<HTMLDivElement>(null);
  const atual = grupos.find((g) => g.id === valor) ?? null;

  useEffect(() => {
    if (!aberto) return;
    const fora = (e: PointerEvent) => !caixa.current?.contains(e.target as Node) && setAberto(false);
    const tecla = (e: KeyboardEvent) => e.key === "Escape" && setAberto(false);
    document.addEventListener("pointerdown", fora);
    document.addEventListener("keydown", tecla);
    return () => {
      document.removeEventListener("pointerdown", fora);
      document.removeEventListener("keydown", tecla);
    };
  }, [aberto]);

  const opcoes: (GrupoNoPainel | null)[] = [null, ...grupos];

  return (
    <div className="seletor" ref={caixa}>
      <button type="button" className="seletor-atual" aria-expanded={aberto} onClick={() => setAberto(!aberto)}>
        <MarcaDoGrupo grupo={atual} />
        <span>{atual ? titulo(atual.nome) : "Todos os grupos"}</span>
        <span className="seta" aria-hidden="true"><Icone nome={aberto ? "chevron-up" : "chevron-down"} /></span>
      </button>
      {aberto && (
        <ul className="seletor-lista">
          {opcoes.map((g) => (
            <li key={g?.id ?? "todos"}>
              <button
                type="button"
                aria-current={(g?.id ?? "") === valor ? "true" : undefined}
                onClick={() => {
                  aoMudar(g?.id ?? "");
                  setAberto(false);
                }}
              >
                <MarcaDoGrupo grupo={g} />
                <span>
                  {g ? titulo(g.nome) : "Todos os grupos"}
                  {g && <small>{g.tipo === "rats" ? "Rateio" : "Vaquinha"}</small>}
                </span>
                {(g?.id ?? "") === valor && <Icone nome="check-lg" />}
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
