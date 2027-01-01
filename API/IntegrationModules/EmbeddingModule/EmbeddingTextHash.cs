using System.Security.Cryptography;
using System.Text;

namespace EmbeddingModule;

public static class EmbeddingTextHash
{
    /// <summary>Includes the model, so a model change never reuses the old model's embeddings.</summary>
    public static string Create(string model, string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{model}\0{text}")));
}
