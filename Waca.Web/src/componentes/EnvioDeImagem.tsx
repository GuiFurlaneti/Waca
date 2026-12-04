import { Icone } from "./Icone";
import { useRef, useState } from "react";
import { LIMITE_DA_IMAGEM } from "./Arquivo";

type Estado = "livre" | "enviando" | "concluido";

/**
 * Botão de importação de imagem. Mantém os formatos aceitos (PNG, JPEG, WebP) e o limite de 1 MB; quem usa decide o que
 * fazer com o arquivo. `aoEscolher` devolve false (ou lança) quando o envio não deu certo.
 */
export function EnvioDeImagem({
  rotulo,
  aoEscolher,
  aoRecusar,
  desabilitado,
}: {
  rotulo: string;
  aoEscolher: (arquivo: File) => void | boolean | Promise<void | boolean>;
  aoRecusar: (motivo: string) => void;
  desabilitado?: boolean;
}) {
  const [estado, setEstado] = useState<Estado>("livre");
  const [nome, setNome] = useState("");
  const espera = useRef<number>(0);

  async function escolher(e: React.ChangeEvent<HTMLInputElement>) {
    const arquivo = e.target.files?.[0];
    e.target.value = "";
    if (!arquivo) return;
    if (arquivo.size > LIMITE_DA_IMAGEM) {
      aoRecusar("A imagem deve ter até 1 MB.");
      return;
    }
    window.clearTimeout(espera.current);
    setNome(arquivo.name);
    setEstado("enviando");
    try {
      const deuCerto = (await aoEscolher(arquivo)) !== false;
      setEstado(deuCerto ? "concluido" : "livre");
      if (deuCerto) espera.current = window.setTimeout(() => setEstado("livre"), 2500);
    } catch {
      setEstado("livre");
    }
  }

  return (
    <label className={`envio ${estado}`} aria-busy={estado === "enviando"}>
      <span className="envio-icone" aria-hidden="true">
        {estado === "enviando" ? (
          <span className="girando" />
        ) : (
          <Icone nome={estado === "concluido" ? "check-lg" : "upload"} />
        )}
      </span>
      <span className="envio-texto">
        <strong>{estado === "enviando" ? "Enviando…" : estado === "concluido" ? "Imagem importada" : rotulo}</strong>
        <small>{estado === "livre" ? "PNG, JPEG ou WebP do seu dispositivo, até 1 MB" : nome}</small>
      </span>
      <input className="so-leitor" type="file" accept="image/png,image/jpeg,image/webp" onChange={(e) => void escolher(e)} disabled={desabilitado || estado === "enviando"} />
    </label>
  );
}
