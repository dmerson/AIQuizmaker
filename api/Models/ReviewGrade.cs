// PostgreSQL native enum: review_grade
// Npgsql maps PascalCase → snake_case values automatically (Again → again, etc.).

namespace QuizMaker.Api.Models;

public enum ReviewGrade { Again, Hard, Good, Easy }
