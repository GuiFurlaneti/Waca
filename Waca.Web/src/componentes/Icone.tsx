/** Ícones do app: Bootstrap Icons, sempre monocromáticos (herdam a cor do texto). */
export const Icone = ({ nome, rotulo }: { nome: string; rotulo?: string }) => (
  <i className={`bi bi-${nome}`} role={rotulo ? "img" : undefined} aria-label={rotulo} aria-hidden={rotulo ? undefined : true} title={rotulo} />
);

/** Logo do Rats (imagem oficial); a cor acompanha o texto, como nos demais ícones. */
export const IconeRats = () => <span className="icone-rato" aria-hidden="true" />;

/** Logo oficial dos Acertos (imagem enviada); a cor acompanha o texto. */
export const IconeAcertos = () => <span className="icone-guaxinim" aria-hidden="true" />;

/** A vaca da marca identifica a Waquinha; a cor acompanha o texto, como nos demais ícones. */
export const IconeWaquinha = () => <span className="icone-vaca" aria-hidden="true" />;

export const IconeDoTipo = ({ tipo }: { tipo: "waquinha" | "rats" }) => (tipo === "rats" ? <IconeRats /> : <IconeWaquinha />);
