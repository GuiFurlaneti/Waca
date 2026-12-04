import { Icone } from "./Icone";
import { useRef, useState } from "react";
import { LIMITE_DE_ORIGEM, prepararImagem } from "./Arquivo";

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
}: {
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
    let pronta: File;
    try {
      pronta = await prepararImagem(arquivo);
    } catch (falha) {
      setEstado("livre");
      // Os detalhes permitem identificar o que o aparelho entregou, sem expor o conteúdo.
      const detalhe = `tipo ${arquivo.type || "não informado"}, ${Math.ceil(arquivo.size / 1024)} KB, ${falha instanceof Error ? falha.name : "erro"}`;
      aoRecusar(`Não foi possível abrir esta imagem neste aparelho (${detalhe}). Tente outra ou um print dela.`);
      return;
    } finally {
      limpar();
    }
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
  );
}
