import { Icone } from "./Icone";
import { useRef, useState } from "react";
import { LIMITE_DE_ORIGEM } from "./Arquivo";
import { Enquadramento, type FormatoDaImagem } from "./Enquadramento";
import { abrirImagem, ErroDeImagem, type Falha, type ImagemAberta } from "./Imagem";

const RECUSAS: Record<Falha, string> = {
  ilegivel: "O celular não liberou a leitura deste arquivo. Se a foto está só na nuvem, baixe-a no aparelho; ou use “Escolher pelos arquivos”.",
  heic: "Este navegador não abre fotos HEIC/HEIF. Escolha uma foto JPEG, PNG ou WebP (na câmera, use o formato “Mais compatível”).",
  formato: "Formato não suportado ou arquivo danificado. Use JPEG, PNG ou WebP.",
};

type Estado = "livre" | "preparando" | "enviando" | "concluido";

/**
 * Botão de importação de imagem. Fotos grandes ou em outro formato são convertidas no aparelho antes de chegar a quem usa, que
 * decide o que fazer com o arquivo. `aoEscolher` devolve false (ou lança) quando o envio não deu certo.
 */
export function EnvioDeImagem({
  rotulo,
  aoEscolher,
  aoRecusar,
  desabilitado,
  textoConcluido = "Imagem selecionada",
  formato = "capa",
}: {
  formato?: FormatoDaImagem;
  rotulo: string;
  aoEscolher: (arquivo: File) => void | boolean | Promise<void | boolean>;
  aoRecusar: (motivo: string) => void;
  desabilitado?: boolean;
  /** Só quem envia na hora deve dizer que a imagem foi enviada. */
  textoConcluido?: string;
}) {
  const [estado, setEstado] = useState<Estado>("livre");
  const [nome, setNome] = useState("");
  const espera = useRef<number>(0);
  const [aberta, setAberta] = useState<ImagemAberta | null>(null);
  const [pelosArquivos, setPelosArquivos] = useState(false);

  async function escolher(e: React.ChangeEvent<HTMLInputElement>) {
    const arquivo = e.target.files?.[0];
    // O campo só é limpo depois de a imagem ser lida.
    const limpar = () => (e.target.value = "");
    if (!arquivo) return;
    // Alguns celulares não informam o tipo; nesse caso, quem decide é o conteúdo.
    if (arquivo.type && !arquivo.type.startsWith("image/")) {
      limpar();
      aoRecusar("Escolha um arquivo de imagem.");
      return;
    }
    if (arquivo.size > LIMITE_DE_ORIGEM) {
      limpar();
      aoRecusar("A imagem é grande demais (máximo de 25 MB).");
      return;
    }
    window.clearTimeout(espera.current);
    setNome(arquivo.name);
    setEstado("preparando");
    setPelosArquivos(false);
    try {
      setAberta(await abrirImagem(arquivo));
    } catch (falha) {
      const motivo = falha instanceof ErroDeImagem ? falha.falha : "formato";
      setEstado("livre");
      setPelosArquivos(motivo === "ilegivel");
      aoRecusar(RECUSAS[motivo]);
    } finally {
      limpar();
    }
  }

  function fecharEnquadramento() {
    aberta?.fechar();
    setAberta(null);
  }

  async function usar(pronta: File) {
    fecharEnquadramento();
    setNome(pronta.name);
    setEstado("enviando");
    try {
      const deuCerto = (await aoEscolher(pronta)) !== false;
      setEstado(deuCerto ? "concluido" : "livre");
      if (deuCerto) espera.current = window.setTimeout(() => setEstado("livre"), 2500);
    } catch {
      setEstado("livre");
    }
  }

  const ocupado = estado === "preparando" || estado === "enviando";

  return (
    <>
    <label className={`envio ${ocupado ? "enviando" : estado}`} aria-busy={ocupado}>
      <span className="envio-icone" aria-hidden="true">
        {ocupado ? (
          <span className="girando" />
        ) : (
          <Icone nome={estado === "concluido" ? "check-lg" : "upload"} />
        )}
      </span>
      <span className="envio-texto">
        <strong>{estado === "preparando" ? "Preparando…" : estado === "enviando" ? "Enviando…" : estado === "concluido" ? textoConcluido : rotulo}</strong>
        <small>{estado === "livre" ? "Foto ou imagem do seu dispositivo" : nome}</small>
      </span>
      <input className="so-leitor" type="file" accept="image/*" onChange={(e) => void escolher(e)} disabled={desabilitado || ocupado} />
    </label>
    {pelosArquivos && (
      // Sem "image/*" o Android abre o seletor de arquivos, que entrega o conteúdo por outro caminho.
      <label className="botao secundario pelos-arquivos">
        Escolher pelos arquivos
        <input className="so-leitor" type="file" accept=".jpg,.jpeg,.png,.webp,.heic,.heif" onChange={(e) => void escolher(e)} />
      </label>
    )}
    {aberta && (
      <Enquadramento
        imagem={aberta}
        formato={formato}
        nome={nome}
        aoConfirmar={(arquivo) => void usar(arquivo)}
        aoCancelar={() => {
          fecharEnquadramento();
          setEstado("livre");
        }}
      />
    )}
    </>
  );
}
