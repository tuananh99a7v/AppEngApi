namespace AppEng.Domain.Enums;

public enum PartOfSpeech
{
    Other = 0,
    Noun = 1,
    Verb = 2,
    Adjective = 3,
    Adverb = 4,
    Pronoun = 5,
    Preposition = 6,
    Conjunction = 7,
    Interjection = 8,
    Phrase = 9,
    Idiom = 10,
    PhrasalVerb = 11,
}

public enum WordSource
{
    Manual = 0,
    Dictionary = 1,
    Ai = 2,
    Import = 3,
}

/// <summary>Chiều học của thẻ. MVP chỉ có Anh → Việt.</summary>
public enum CardType
{
    Recognition = 0,
}

public enum CardState
{
    New = 0,
    Learning = 1,
    Review = 2,
    Relearning = 3,
}

public enum ReviewRating
{
    Again = 1,
    Hard = 2,
    Good = 3,
    Easy = 4,
}

public enum ReviewMode
{
    Flashcard = 0,
    Choice = 1,
    Typing = 2,
    Dictation = 3,
}
