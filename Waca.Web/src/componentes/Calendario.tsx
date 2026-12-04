import { Icone } from "./Icone";
import { useState } from "react";
import { dia, hoje } from "./Formato";

const MESES = ["Janeiro", "Fevereiro", "Março", "Abril", "Maio", "Junho", "Julho", "Agosto", "Setembro", "Outubro", "Novembro", "Dezembro"];
const iso = (a: number, m: number, d: number) => `${a}-${String(m + 1).padStart(2, "0")}-${String(d).padStart(2, "0")}`;

/** Seletor de data visual (dia, mês e ano). Datas futuras não podem ser escolhidas. `valor` é "AAAA-MM-DD". */
export function Calendario({ rotulo, valor, aoMudar, permiteFuturo = false }: {
  rotulo: string;
  valor: string;
  aoMudar: (valor: string) => void;
  /** Vencimentos podem estar à frente; pagamentos e despesas, não. */
  permiteFuturo?: boolean;
}) {
  const [aberto, setAberto] = useState(false);
  const [mes, setMes] = useState(() => {
    const [a, m] = (valor || hoje()).split("-").map(Number);
    return { ano: a!, mes: m! - 1 };
  });
  const atual = hoje();
  const limite = permiteFuturo ? "9999-12-31" : atual;
  const anoAtual = Number(atual.slice(0, 4));
  const vazios = new Date(mes.ano, mes.mes, 1).getDay();
  const dias = new Date(mes.ano, mes.mes + 1, 0).getDate();
  const mover = (passo: number) => {
    const d = new Date(mes.ano, mes.mes + passo, 1);
    setMes({ ano: d.getFullYear(), mes: d.getMonth() });
  };

  return (
    <div className="calendario" onKeyDown={(e) => aberto && e.key === "Escape" && (e.preventDefault(), setAberto(false))}>
      <span className="rotulo">{rotulo}</span>
      <button type="button" className="campo-data" aria-expanded={aberto} onClick={() => setAberto(!aberto)}>
        <Icone nome="calendar3" /> {valor ? dia(valor) : "Escolher o dia"}
      </button>
      {aberto && (
        <div className="calendario-painel">
          <div className="calendario-topo">
            <button type="button" onClick={() => mover(-1)} aria-label="Mês anterior"><Icone nome="chevron-left" /></button>
            <select aria-label="Mês" value={mes.mes} onChange={(e) => setMes({ ...mes, mes: Number(e.target.value) })}>
              {MESES.map((nome, i) => (
                <option key={nome} value={i}>{nome}</option>
              ))}
            </select>
            <select aria-label="Ano" value={mes.ano} onChange={(e) => setMes({ ...mes, ano: Number(e.target.value) })}>
              {Array.from({ length: permiteFuturo ? 19 : 8 }, (_, i) => anoAtual + (permiteFuturo ? 11 : 0) - i).map((a) => (
                <option key={a} value={a}>{a}</option>
              ))}
            </select>
            <button type="button" onClick={() => mover(1)} aria-label="Próximo mês" disabled={iso(mes.ano, mes.mes, dias) >= limite}><Icone nome="chevron-right" /></button>
          </div>
          <div className="calendario-grade">
            {["D", "S", "T", "Q", "Q", "S", "S"].map((d, i) => (
              <span key={i} className="semana" aria-hidden="true">{d}</span>
            ))}
            {Array.from({ length: vazios }, (_, i) => (
              <span key={`v${i}`} />
            ))}
            {Array.from({ length: dias }, (_, i) => {
              const data = iso(mes.ano, mes.mes, i + 1);
              return (
                <button
                  key={data}
                  type="button"
                  className={data === valor ? "escolhido" : data === atual ? "atual" : undefined}
                  aria-pressed={data === valor}
                  aria-label={dia(data)}
                  disabled={data > limite}
                  onClick={() => {
                    aoMudar(data);
                    setAberto(false);
                  }}
                >
                  {i + 1}
                </button>
              );
            })}
          </div>
        </div>
      )}
    </div>
  );
}
