namespace SaveLink.Core.Services;

public interface IAvaliadorRegrasIgnoradas
{
    bool DeveIgnorar(string caminhoRelativo);
}
