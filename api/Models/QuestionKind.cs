// PostgreSQL native enum: question_kind
// Npgsql maps PascalCase → snake_case values automatically (MultipleChoice → multiple_choice).

namespace QuizMaker.Api.Models;

public enum QuestionKind { MultipleChoice, Cloze, OpenRecall }
