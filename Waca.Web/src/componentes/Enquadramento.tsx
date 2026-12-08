import { useRef, useState } from "react";
import { createPortal } from "react-dom";
import { recortar, type ImagemAberta } from "./Imagem";
import { Modal } from "./Modal";

export type FormatoDaImagem = "perfil" | "capa";

/** Mesma proporção usada onde a imagem aparece (ver `.capa` e `.r071-plan-cover` no CSS). */
const PROPORCAO: Record<FormatoDaImagem, number> = { perfil: 1, capa: 5 / 2 };
const LARGURA_MAXIMA: Record<FormatoDaImagem, number> = { perfil: 800, capa: 1600 };
const ZOOM_MAXIMO = 4;

/**
 * Escolha do enquadramento antes de usar a imagem: arrastar move, pinça ou controle aproximam. As contas usam a largura
 * da moldura como unidade, então o que aparece é exatamente o que será recortado.
 */
export function Enquadramento({
  imagem,
  formato,
  nome,
  aoConfirmar,
  aoCancelar,
}: {
  imagem: ImagemAberta;
  formato: FormatoDaImagem;
  nome: string;
  aoConfirmar: (arquivo: File) => void;
  aoCancelar: () => void;
}) {
  const proporcao = PROPORCAO[formato];
  const altura = 1 / proporcao;
  const [vista, setVista] = useState({ zoom: 1, x: 0, y: 0 });
  const [ocupado, setOcupado] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const foto = useRef<HTMLImageElement>(null);
  const dedos = useRef(new Map<number, { x: number; y: number }>());

  const medidas = (zoom: number) => {
    const escala = Math.max(1 / imagem.largura, altura / imagem.altura) * zoom;
    return { escala, largura: imagem.largura * escala, altura: imagem.altura * escala };
  };
  const limitar = (zoom: number, x: number, y: number) => {
    const z = Math.min(ZOOM_MAXIMO, Math.max(1, zoom));
    const m = medidas(z);
    const folgaX = Math.max(0, (m.largura - 1) / 2);
    const folgaY = Math.max(0, (m.altura - altura) / 2);
    return { zoom: z, x: Math.min(folgaX, Math.max(-folgaX, x)), y: Math.min(folgaY, Math.max(-folgaY, y)) };
  };
  const mover = (dx: number, dy: number) => setVista((v) => limitar(v.zoom, v.x + dx, v.y + dy));
  const aproximar = (fator: number) => setVista((v) => limitar(v.zoom * fator, v.x * fator, v.y * fator));

  const m = medidas(vista.zoom);
  const esquerda = (1 - m.largura) / 2 + vista.x;
  const topo = (altura - m.altura) / 2 + vista.y;

  function arrastar(e: React.PointerEvent<HTMLDivElement>) {
    const anterior = dedos.current.get(e.pointerId);
    if (!anterior) return;
    const agora = { x: e.clientX, y: e.clientY };
    const outro = [...dedos.current].find(([id]) => id !== e.pointerId)?.[1];
    dedos.current.set(e.pointerId, agora);
    if (outro) {
      const antes = Math.hypot(anterior.x - outro.x, anterior.y - outro.y);
      if (antes > 0) aproximar(Math.hypot(agora.x - outro.x, agora.y - outro.y) / antes);
      return;
    }
    const lado = e.currentTarget.clientWidth;
    mover((agora.x - anterior.x) / lado, (agora.y - anterior.y) / lado);
  }

  const soltar = (e: React.PointerEvent) => dedos.current.delete(e.pointerId);

  function teclas(e: React.KeyboardEvent) {
    const passo = 0.02;
    const acoes: Record<string, () => void> = {
      ArrowLeft: () => mover(-passo, 0),
      ArrowRight: () => mover(passo, 0),
      ArrowUp: () => mover(0, -passo),
      ArrowDown: () => mover(0, passo),
      "+": () => aproximar(1.1),
      "-": () => aproximar(1 / 1.1),
    };
    const acao = acoes[e.key];
    if (!acao) return;
    e.preventDefault();
    acao();
  }

  async function confirmar() {
    setOcupado(true);
    setErro(null);
    try {
      const arquivo = await recortar(
        foto.current!,
        { x: -esquerda / m.escala, y: -topo / m.escala, largura: 1 / m.escala, altura: altura / m.escala },
        LARGURA_MAXIMA[formato],
        nome,
      );
      aoConfirmar(arquivo);
    } catch {
      setErro("Não foi possível recortar a imagem. Tente outra.");
      setOcupado(false);
    }
  }

  return createPortal(
    <Modal titulo={formato === "perfil" ? "Posicionar foto" : "Posicionar capa"} aoFechar={aoCancelar}>
      <p className="apoio">Arraste para posicionar e use o zoom. A área visível é a que será usada.</p>
      <div
        className={`moldura ${formato}`}
        style={{ aspectRatio: String(proporcao) }}
        tabIndex={0}
        role="application"
        aria-label="Área de enquadramento. Setas movem a imagem; mais e menos ajustam o zoom."
        onPointerDown={(e) => {
          e.currentTarget.setPointerCapture(e.pointerId);
          dedos.current.set(e.pointerId, { x: e.clientX, y: e.clientY });
        }}
        onPointerMove={arrastar}
        onPointerUp={soltar}
        onPointerCancel={soltar}
        onWheel={(e) => aproximar(e.deltaY < 0 ? 1.08 : 1 / 1.08)}
        onKeyDown={teclas}
      >
        <img
          ref={foto}
          src={imagem.url}
          alt="Pré-visualização"
          draggable={false}
          style={{ left: `${esquerda * 100}%`, top: `${(topo / altura) * 100}%`, width: `${m.largura * 100}%`, height: `${(m.altura / altura) * 100}%` }}
        />
      </div>
      <label className="zoom">
        <span>Zoom</span>
        <input type="range" min={1} max={ZOOM_MAXIMO} step={0.01} value={vista.zoom} onChange={(e) => aproximar(Number(e.target.value) / vista.zoom)} />
      </label>
      {erro && (
        <p className="erro" role="alert">
          {erro}
        </p>
      )}
      <button type="button" className="principal" disabled={ocupado} onClick={() => void confirmar()}>
        {ocupado ? "Preparando…" : "Usar este enquadramento"}
      </button>
      <button type="button" className="secundario" onClick={aoCancelar}>
        Cancelar
      </button>
    </Modal>,
    document.body,
  );
}
