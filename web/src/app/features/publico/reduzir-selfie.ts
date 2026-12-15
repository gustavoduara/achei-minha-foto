/** Lado maior da selfie enviada: o suficiente para achar o rosto, bem abaixo do que o celular produz. */
export const LADO_MAXIMO = 1280;

/**
 * Reduz a foto antes de enviar: gasta menos dados móveis e passa do limite de tamanho da API.
 * Se o navegador não conseguir decodificar, envia o arquivo original e a API decide.
 */
export async function reduzirSelfie(arquivo: Blob): Promise<Blob> {
  try {
    const imagem = await createImageBitmap(arquivo);
    const escala = Math.min(1, LADO_MAXIMO / Math.max(imagem.width, imagem.height));
    const tela = document.createElement('canvas');
    tela.width = Math.round(imagem.width * escala);
    tela.height = Math.round(imagem.height * escala);
    tela.getContext('2d')!.drawImage(imagem, 0, 0, tela.width, tela.height);
    imagem.close();
    return await new Promise<Blob>((resolver, rejeitar) =>
      tela.toBlob((blob) => (blob ? resolver(blob) : rejeitar()), 'image/jpeg', 0.9),
    );
  } catch {
    return arquivo;
  }
}
