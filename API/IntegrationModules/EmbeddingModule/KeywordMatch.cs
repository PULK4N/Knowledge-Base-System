namespace EmbeddingModule;

public enum KeywordMatch
{
    /// <summary>A text must contain every keyword.</summary>
    All,

    /// <summary>One keyword is enough. Texts with more of the keywords come first.</summary>
    Any
}
