/** Leitura, decodificação e recorte de imagens escolhidas no aparelho. */

import { LIMITE_DA_IMAGEM } from "./Arquivo";

export type Falha = "ilegivel" | "heic" | "formato";

export class ErroDeImagem extends Error {
  constructor(public readonly falha: Falha) {
    super(falha);
    this.name = "ErroDeImagem";
  }
}

/** Imagem aberta, já na orientação certa, pronta para ser enquadrada. `fechar` libera a memória. */
export interface ImagemAberta {
  url: string;
  largura: number;
  altura: number;
  fechar: () => void;
}

const MAIOR_LADO_DE_TRABALHO = 3200;

const pelaLeitura = (arquivo: Blob, modo: "buffer" | "data") =>
  new Promise<ArrayBuffer | string>((resolver, rejeitar) => {
    const leitor = new FileReader();
    leitor.onload = () => resolver(leitor.result!);
    leitor.onerror = () => rejeitar(leitor.error);
    if (modo === "buffer") leitor.readAsArrayBuffer(arquivo);
    else leitor.readAsDataURL(arquivo);
  });

const pelaUrl = async (arquivo: Blob) => {
  const url = URL.createObjectURL(arquivo);
  try {
    return await (await fetch(url)).arrayBuffer();
  } finally {
    URL.revokeObjectURL(url);
  }
};

/** Alguns celulares falham em um jeito de ler e entregam o arquivo por outro; por isso há várias tentativas. */
async function lerBytes(arquivo: File): Promise<ArrayBuffer | null> {
  const tentativas = [
    () => arquivo.arrayBuffer(),
    () => pelaLeitura(arquivo, "buffer") as Promise<ArrayBuffer>,
    () => pelaUrl(arquivo),
    async () => {
      await new Promise((r) => window.setTimeout(r, 600));
      return (await pelaLeitura(arquivo.slice(0, arquivo.size, arquivo.type), "buffer")) as ArrayBuffer;
    },
  ];
  for (const tentar of tentativas) {
    try {
      const bytes = await tentar();
      if (bytes.byteLength > 0) return bytes;
    } catch {
      // tenta o próximo jeito
    }
  }
  return null;
}

/** Formato real, pelos primeiros bytes: o tipo informado pelo celular pode vir vazio ou errado. */
function formatoReal(bytes: ArrayBuffer): string | null {
  const b = new Uint8Array(bytes.slice(0, 12));
  const texto = (de: number, ate: number) => String.fromCharCode(...b.slice(de, ate));
  if (b[0] === 0xff && b[1] === 0xd8 && b[2] === 0xff) return "image/jpeg";
  if (b[0] === 0x89 && texto(1, 4) === "PNG") return "image/png";
  if (texto(0, 4) === "RIFF" && texto(8, 12) === "WEBP") return "image/webp";
  if (texto(4, 8) === "ftyp" && /hei|hev|mif1|msf1/.test(texto(8, 12))) return "image/heic";
  return null;
}

type Decodificada = { imagem: CanvasImageSource; largura: number; altura: number; fechar: () => void };

async function peloElemento(endereco: string, liberar: () => void): Promise<Decodificada> {
  const elemento = new Image();
  elemento.src = endereco;
  try {
    await elemento.decode();
  } catch (falha) {
    liberar();
    throw falha;
  }
  return { imagem: elemento, largura: elemento.naturalWidth, altura: elemento.naturalHeight, fechar: liberar };
}

/** `createImageBitmap`, depois `<img>` por endereço temporário e, por último, por `data:`. A orientação EXIF é respeitada. */
async function decodificar(origem: Blob): Promise<Decodificada | null> {
  const tentativas: (() => Promise<Decodificada>)[] = [
    async () => {
      const mapa = await createImageBitmap(origem, { imageOrientation: "from-image" });
      return { imagem: mapa, largura: mapa.width, altura: mapa.height, fechar: () => mapa.close() };
    },
    () => {
      const url = URL.createObjectURL(origem);
      return peloElemento(url, () => URL.revokeObjectURL(url));
    },
    async () => peloElemento((await pelaLeitura(origem, "data")) as string, () => {}),
  ];
  for (const tentar of tentativas) {
    try {
      const aberta = await tentar();
      if (aberta.largura > 0 && aberta.altura > 0) return aberta;
      aberta.fechar();
    } catch {
      // tenta o próximo jeito
    }
  }
  return null;
}

const tela = (largura: number, altura: number) => {
  const t = document.createElement("canvas");
  t.width = Math.max(1, Math.round(largura));
  t.height = Math.max(1, Math.round(altura));
  const pincel = t.getContext("2d");
  if (!pincel) throw new ErroDeImagem("formato");
  // JPEG não tem transparência: o fundo fica branco.
  pincel.fillStyle = "#fff";
  pincel.fillRect(0, 0, t.width, t.height);
  pincel.imageSmoothingQuality = "high";
  return { t, pincel };
};

const emJpeg = (t: HTMLCanvasElement, qualidade: number) => new Promise<Blob | null>((r) => t.toBlob(r, "image/jpeg", qualidade));

export async function abrirImagem(arquivo: File): Promise<ImagemAberta> {
  const bytes = await lerBytes(arquivo);
  const formato = bytes ? formatoReal(bytes) : null;
  const copia = bytes ? new Blob([bytes], { type: formato ?? arquivo.type }) : null;
  // Sem os bytes, o decodificador ainda pode conseguir ler o arquivo original por conta própria.
  const origem = (copia && (await decodificar(copia))) || (await decodificar(arquivo));
  if (!origem) {
    if (formato === "image/heic" || /\.hei[cf]$/i.test(arquivo.name)) throw new ErroDeImagem("heic");
    throw new ErroDeImagem(bytes ? "formato" : "ilegivel");
  }
  try {
    const escala = Math.min(1, MAIOR_LADO_DE_TRABALHO / Math.max(origem.largura, origem.altura));
    const { t, pincel } = tela(origem.largura * escala, origem.altura * escala);
    pincel.drawImage(origem.imagem, 0, 0, t.width, t.height);
    const normalizada = await emJpeg(t, 0.95);
    if (!normalizada) throw new ErroDeImagem("formato");
    const url = URL.createObjectURL(normalizada);
    return { url, largura: t.width, altura: t.height, fechar: () => URL.revokeObjectURL(url) };
  } finally {
    origem.fechar();
  }
}

/** Recorta o trecho escolhido e entrega um JPEG dentro do limite do servidor, sem ampliar além do original. */
export async function recortar(
  elemento: CanvasImageSource,
  trecho: { x: number; y: number; largura: number; altura: number },
  larguraMaxima: number,
  nome: string,
): Promise<File> {
  for (let largura = Math.min(larguraMaxima, trecho.largura); largura >= 160; largura *= 0.75) {
    const { t, pincel } = tela(largura, (largura * trecho.altura) / trecho.largura);
    pincel.drawImage(elemento, trecho.x, trecho.y, trecho.largura, trecho.altura, 0, 0, t.width, t.height);
    for (const qualidade of [0.92, 0.85, 0.75]) {
      const pronta = await emJpeg(t, qualidade);
      if (pronta && pronta.size <= LIMITE_DA_IMAGEM) return new File([pronta], nome.replace(/\.[^.]*$/, "") + ".jpg", { type: "image/jpeg" });
    }
    if (largura * 0.75 < 160) break;
  }
  throw new ErroDeImagem("formato");
}
