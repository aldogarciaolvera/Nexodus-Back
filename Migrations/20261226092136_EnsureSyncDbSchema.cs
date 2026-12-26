using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nexodus_Back.Migrations
{
    /// <inheritdoc />
    public partial class EnsureSyncDbSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "Height" double precision NOT NULL DEFAULT 0.0;
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "Weight" double precision NOT NULL DEFAULT 0.0;
                ALTER TABLE "Routines" ADD COLUMN IF NOT EXISTS "TargetDay" integer NULL;

                CREATE TABLE IF NOT EXISTS "WorkoutLogs" (
                    "Id" uuid NOT NULL,
                    "UserId" uuid NOT NULL,
                    "RoutineId" uuid NOT NULL,
                    "DurationInSeconds" integer NOT NULL,
                    "CompletedExercisesCount" integer NOT NULL,
                    "DateCompleted" timestamp with time zone NOT NULL,
                    "CreatedAt" timestamp with time zone NOT NULL,
                    CONSTRAINT "PK_WorkoutLogs" PRIMARY KEY ("Id"),
                    CONSTRAINT "FK_WorkoutLogs_Routines_RoutineId" FOREIGN KEY ("RoutineId") REFERENCES "Routines" ("Id") ON DELETE CASCADE,
                    CONSTRAINT "FK_WorkoutLogs_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
                );

                CREATE INDEX IF NOT EXISTS "IX_WorkoutLogs_RoutineId" ON "WorkoutLogs" ("RoutineId");
                CREATE INDEX IF NOT EXISTS "IX_WorkoutLogs_UserId" ON "WorkoutLogs" ("UserId");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Intentionally a no-op because this idempotent repair migration
            // backfills schema elements that may already exist from SyncDB.
        }
    }
}
