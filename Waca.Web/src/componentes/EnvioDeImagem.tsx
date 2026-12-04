import { Icone } from "./Icone";
import { useRef, useState } from "react";
import { FORMATOS_ACEITOS, LIMITE_DE_ORIGEM, prepararImagem } from "./Arquivo";

type Estado = "livre" | "preparando" | "enviando" | "concluido";

/**
 * Botão de importação de imagem (PNG, JPEG, WebP). Fotos acima de 1 MB são reduzidas antes de chegar a quem usa, que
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
    e.target.value = "";
    if (!arquivo) return;
    if (!FORMATOS_ACEITOS.includes(arquivo.type)) {
      aoRecusar("Use uma imagem PNG, JPEG ou WebP.");
      return;
    }
    if (arquivo.size > LIMITE_DE_ORIGEM) {
      aoRecusar("A imagem é grande demais (máximo de 25 MB).");
      return;
    }
    window.clearTimeout(espera.current);
    setNome(arquivo.name);
    setEstado("preparando");
    let pronta: File;
    try {
      pronta = await prepararImagem(arquivo);
    } catch {
      setEstado("livre");
      aoRecusar("Não foi possível ler esta imagem. Escolha outra.");
      return;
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
        <small>{estado === "livre" ? "PNG, JPEG ou WebP do seu dispositivo" : nome}</small>
      </span>
      <input className="so-leitor" type="file" accept="image/png,image/jpeg,image/webp" onChange={(e) => void escolher(e)} disabled={desabilitado || ocupado} />
    </label>
  );
}
