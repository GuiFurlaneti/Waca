import { useState } from "react";
import { moeda, saldoEmTexto } from "./Formato";

const diaCurto = (iso: string) => new Date(`${iso}T12:00:00`).toLocaleDateString("pt-BR", { day: "2-digit", month: "2-digit" });

const L = 600;
const A = 200;
const M = { cima: 12, direita: 12, baixo: 24, esquerda: 64 };

/** Evolução do saldo: uma série, linha de 2 px, zero destacado, tooltip por ponto e tabela equivalente. */
export function EvolucaoDoSaldo({ pontos: movimentos }: { pontos: { data: string; saldo: string }[] }) {
  // Antes do primeiro movimento o saldo era zero: o ponto de partida torna a linha legível desde o primeiro dia.
  const vespera = new Date(`${movimentos[0]!.data}T12:00:00`);
  vespera.setDate(vespera.getDate() - 1);
  const pontos = [{ data: vespera.toLocaleDateString("en-CA"), saldo: "0.00" }, ...movimentos];
  const [ativo, setAtivo] = useState<number | null>(null);
  const valores = pontos.map((p) => Number(p.saldo));
  let min = Math.min(0, ...valores);
  let max = Math.max(0, ...valores);
  if (min === max) max = min + 1;

  const x = (i: number) => M.esquerda + (pontos.length === 1 ? 0.5 : i / (pontos.length - 1)) * (L - M.esquerda - M.direita);
  const y = (v: number) => M.cima + ((max - v) / (max - min)) * (A - M.cima - M.baixo);
  const caminho = valores.map((v, i) => `${i ? "L" : "M"}${x(i)},${y(v)}`).join(" ");

  function mover(e: React.PointerEvent<SVGSVGElement>) {
    const caixa = e.currentTarget.getBoundingClientRect();
    const px = ((e.clientX - caixa.left) / caixa.width) * L;
    let perto = 0;
    for (let i = 1; i < pontos.length; i++) if (Math.abs(x(i) - px) < Math.abs(x(perto) - px)) perto = i;
    setAtivo(perto);
  }

  return (
    <figure className="grafico">
      <svg viewBox={`0 0 ${L} ${A}`} role="img" aria-label="Evolução do saldo ao longo do tempo" onPointerMove={mover} onPointerDown={mover} onPointerLeave={() => setAtivo(null)}>
        {[...new Set([max, 0, min])].map((v) => (
          <g key={v}>
            <line x1={M.esquerda} x2={L - M.direita} y1={y(v)} y2={y(v)} className={v === 0 ? "zero" : "grade"} />
            <text x={M.esquerda - 8} y={y(v) + 4} textAnchor="end">
              {moeda(String(v))}
            </text>
          </g>
        ))}
        <path d={caminho} className="linha" />
        {pontos.length === 1 && <circle cx={x(0)} cy={y(valores[0]!)} r={5} className="ponto" />}
        {ativo !== null && (
          <>
            <line x1={x(ativo)} x2={x(ativo)} y1={M.cima} y2={A - M.baixo} className="grade" />
            <circle cx={x(ativo)} cy={y(valores[ativo]!)} r={5} className="ponto" />
          </>
        )}
        <text x={M.esquerda} y={A - 6}>
          {diaCurto(pontos[0]!.data)}
        </text>
        {pontos.length > 1 && (
          <text x={L - M.direita} y={A - 6} textAnchor="end">
            {diaCurto(pontos[pontos.length - 1]!.data)}
          </text>
        )}
      </svg>
      <figcaption aria-live="polite">
        {ativo === null ? "Toque ou passe o cursor para ver o valor de cada dia." : `${diaCurto(pontos[ativo]!.data)}: ${saldoEmTexto(pontos[ativo]!.saldo)}`}
      </figcaption>
      <details>
        <summary>Ver como tabela</summary>
        <table>
          <thead>
            <tr>
              <th>Dia</th>
              <th>Saldo</th>
            </tr>
          </thead>
          <tbody>
            {pontos.map((p) => (
              <tr key={p.data}>
                <td>{diaCurto(p.data)}</td>
                <td>{saldoEmTexto(p.saldo)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </details>
    </figure>
  );
}

/** Barras horizontais de uma só cor, com rótulo e valor em texto. */
export function Barras({ itens }: { itens: { chave: string; nome: string; valor: number }[] }) {
  const max = Math.max(...itens.map((i) => i.valor), 1);
  return (
    <ul className="barras">
      {itens.map((i) => (
        <li key={i.chave} title={`${i.nome}: ${moeda(String(i.valor))}`}>
          <span className="barra-rotulo">
            <span>{i.nome}</span>
            <strong>{moeda(String(i.valor))}</strong>
          </span>
          <span className="trilho" aria-hidden="true">
            <span style={{ width: `${(i.valor / max) * 100}%` }} />
          </span>
        </li>
      ))}
    </ul>
  );
}
