import { moeda, valorEmReais } from "./Formato";

export interface Plano {
  meta: string;
  cota: string;
  /** Só para a prévia; não é gravado. */
  previstos: string;
  confirmado: boolean;
}

export const PLANO_VAZIO: Plano = { meta: "", cota: "", previstos: "", confirmado: false };

const centavos = (texto: string) => Math.round(Number(valorEmReais(texto)) * 100);

/** Arrecadação prevista (quantidade × cota) quando difere da meta; null quando não há o que confirmar. */
export function divergencia({ meta, cota, previstos }: Plano): string | null {
  const pessoas = Number(previstos);
  if (!valorEmReais(meta) || !valorEmReais(cota) || !Number.isInteger(pessoas) || pessoas < 1) return null;
  const previsto = centavos(cota) * pessoas;
  return previsto === centavos(meta) ? null : String(previsto / 100);
}

export const planoInvalido = ({ meta, cota }: Plano) => valorEmReais(meta) === null || valorEmReais(cota) === null;

/** Há diferença entre meta e cotas e a pessoa ainda não confirmou que é isso mesmo. */
export const faltaConfirmar = (plano: Plano) => divergencia(plano) !== null && !plano.confirmado;

export function CamposDoPlano({ id, plano, aoMudar }: { id: string; plano: Plano; aoMudar: (plano: Plano) => void }) {
  // Qualquer mudança nos números pede nova confirmação.
  const mudar = (campo: "meta" | "cota" | "previstos", valor: string) => aoMudar({ ...plano, [campo]: valor, confirmado: false });
  const pessoas = Number(plano.previstos);
  const total = valorEmReais(plano.cota) && Number.isInteger(pessoas) && pessoas > 0 ? String((centavos(plano.cota) * pessoas) / 100) : null;
  const diferente = divergencia(plano);

  return (
    <>
      <label htmlFor={`${id}-meta`}>Valor prospectado (R$, opcional)</label>
      <input id={`${id}-meta`} inputMode="decimal" autoComplete="off" placeholder="Ex.: 1.200,00" value={plano.meta} onChange={(e) => mudar("meta", e.target.value)} />
      <label htmlFor={`${id}-cota`}>Cota por participante (R$, opcional)</label>
      <input id={`${id}-cota`} inputMode="decimal" autoComplete="off" placeholder="Ex.: 120,00" value={plano.cota} onChange={(e) => mudar("cota", e.target.value)} />
      {planoInvalido(plano) && <p className="erro">Use valores positivos em reais, como 1.200,50.</p>}
      <label htmlFor={`${id}-previstos`}>Participantes previstos, contando o criador (só para a prévia)</label>
      <input id={`${id}-previstos`} inputMode="numeric" autoComplete="off" value={plano.previstos} onChange={(e) => mudar("previstos", e.target.value.replace(/\D/g, "").slice(0, 4))} />
      {total && (
        <p className="apoio" role="status">
          Prévia: {pessoas} × {moeda(valorEmReais(plano.cota)!)} = {moeda(total)}
        </p>
      )}
      {diferente && (
        <>
          <p className="erro">
            A prévia ({moeda(diferente)}) é diferente do valor prospectado ({moeda(valorEmReais(plano.meta)!)}).
          </p>
          <label className="confirmacao">
            <input type="checkbox" checked={plano.confirmado} onChange={(e) => aoMudar({ ...plano, confirmado: e.target.checked })} /> Confirmo estes valores
          </label>
        </>
      )}
    </>
  );
}
