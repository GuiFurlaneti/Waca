import type { Membro } from "../api";
import { moeda } from "./Formato";

type Cota = NonNullable<Membro["cota"]>;

/** Só está quitada quando o servidor diz que não falta nada. */
export const cotaQuitada = (cota: Cota) => Number(cota.restante) <= 0;

/** Sem os centavos quando são zero, para caber sob a foto. */
const curto = (valor: string) => moeda(valor).replace(/,00$/, "");

/** Linha sob a foto: "Quitado", "Falta R$ 50,00" ou "Pago R$ 100 de R$ 150". */
export function SituacaoCurtaDaCota({ cota }: { cota: Cota }) {
  if (cotaQuitada(cota)) return <span className="situacao-cota quitada">Quitado</span>;
  return <span className="situacao-cota">{Number(cota.pago) > 0 ? `Pago ${curto(cota.pago)} de ${curto(cota.cota)}` : `Falta ${moeda(cota.restante)}`}</span>;
}

/** Com a opção "Exibir para todos os pagamentos faltantes": só o que falta, inclusive zero para quem quitou. */
export function FaltaDaCota({ falta }: { falta: string }) {
  const quitada = Number(falta) <= 0;
  return <span className={quitada ? "situacao-cota quitada" : "situacao-cota"}>Falta {moeda(falta)}</span>;
}
