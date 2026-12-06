using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NileSpice.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Accounts and roles get Guid ids instead of numbers, so nobody can guess one and the ids don't tell how many accounts there
    /// are. Everything that points at an account or a role moves along, and undoing it gives everyone a number again.
    /// </summary>
    public partial class AccountGuids : Migration
    {
        private static readonly string[] Principals = ["AspNetUsers", "AspNetRoles"];

        // The history has no foreign key, because it keeps the entries of deleted accounts.
        private static readonly Link[] Links =
        [
            new("AspNetRoleClaims", "RoleId", "AspNetRoles", Required: true, ReferentialAction.Cascade, Indexed: true),
            new("AspNetUserRoles", "RoleId", "AspNetRoles", Required: true, ReferentialAction.Cascade, Indexed: true),
            new("AspNetUserClaims", "UserId", "AspNetUsers", Required: true, ReferentialAction.Cascade, Indexed: true),
            new("AspNetUserLogins", "UserId", "AspNetUsers", Required: true, ReferentialAction.Cascade, Indexed: true),
            new("AspNetUserRoles", "UserId", "AspNetUsers", Required: true, ReferentialAction.Cascade, Indexed: false),
            new("AspNetUserTokens", "UserId", "AspNetUsers", Required: true, ReferentialAction.Cascade, Indexed: false),
            new("Bookings", "UserId", "AspNetUsers", Required: true, ReferentialAction.Cascade, Indexed: true),
            new("Ratings", "UserId", "AspNetUsers", Required: false, ReferentialAction.SetNull, Indexed: true),
            new("Activities", "UserId", "AspNetUsers", Required: false, OnDelete: null, Indexed: true),
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            DropLinkKeys(migrationBuilder);
            foreach (var table in Principals) migrationBuilder.DropPrimaryKey(name: $"PK_{table}", table: table);

            foreach (var table in Principals) migrationBuilder.AddColumn<Guid>(name: "NewId", table: table, type: "uniqueidentifier", nullable: true);
            foreach (var link in Links) migrationBuilder.AddColumn<Guid>(name: "New" + link.Column, table: link.Table, type: "uniqueidentifier", nullable: true);

            foreach (var table in Principals) migrationBuilder.Sql(OrderedGuids(table));
            foreach (var link in Links)
            {
                migrationBuilder.Sql($"UPDATE t SET [New{link.Column}] = p.[NewId] FROM [{link.Table}] t JOIN [{link.Principal}] p ON p.[Id] = t.[{link.Column}];");
            }

            // A deleted account keeps one id for all of its history.
            migrationBuilder.Sql("""
                DECLARE @gone TABLE ([OldId] int PRIMARY KEY, [NewId] uniqueidentifier NOT NULL);
                INSERT INTO @gone ([OldId], [NewId])
                SELECT [UserId], NEWID() FROM (SELECT DISTINCT [UserId] FROM [Activities] WHERE [UserId] IS NOT NULL AND [NewUserId] IS NULL) AS gone;
                UPDATE a SET [NewUserId] = g.[NewId] FROM [Activities] a JOIN @gone g ON g.[OldId] = a.[UserId];
                """);

            Swap(migrationBuilder, "New", "uniqueidentifier");
            foreach (var table in Principals) migrationBuilder.Sql($"ALTER TABLE [{table}] ALTER COLUMN [Id] uniqueidentifier NOT NULL;");
            AddKeys(migrationBuilder);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            DropLinkKeys(migrationBuilder);

            foreach (var table in Principals)
            {
                migrationBuilder.Sql($"ALTER TABLE [{table}] ADD [OldId] int IDENTITY(1, 1) NOT NULL;");
                migrationBuilder.Sql(NumberInOrder(table));
                migrationBuilder.DropPrimaryKey(name: $"PK_{table}", table: table);
            }

            foreach (var link in Links) migrationBuilder.AddColumn<int>(name: "Old" + link.Column, table: link.Table, type: "int", nullable: true);
            foreach (var link in Links)
            {
                migrationBuilder.Sql($"UPDATE t SET [Old{link.Column}] = p.[OldId] FROM [{link.Table}] t JOIN [{link.Principal}] p ON p.[Id] = t.[{link.Column}];");
            }

            // Deleted accounts get numbers after the others, and new accounts start after those, so no history gets mixed up.
            migrationBuilder.Sql("""
                DECLARE @last int = (SELECT ISNULL(MAX([OldId]), 0) FROM [AspNetUsers]);
                DECLARE @gone TABLE ([Id] uniqueidentifier PRIMARY KEY, [OldId] int NOT NULL);
                INSERT INTO @gone ([Id], [OldId])
                SELECT [UserId], @last + ROW_NUMBER() OVER (ORDER BY [UserId])
                FROM (SELECT DISTINCT [UserId] FROM [Activities] WHERE [UserId] IS NOT NULL AND [OldUserId] IS NULL) AS gone;
                UPDATE a SET [OldUserId] = g.[OldId] FROM [Activities] a JOIN @gone g ON g.[Id] = a.[UserId];
                IF EXISTS (SELECT 1 FROM @gone)
                BEGIN
                    DECLARE @seed int = (SELECT MAX([OldId]) FROM @gone) + CASE WHEN EXISTS (SELECT 1 FROM [AspNetUsers]) THEN 0 ELSE 1 END;
                    DBCC CHECKIDENT ('AspNetUsers', RESEED, @seed) WITH NO_INFOMSGS;
                END
                """);

            Swap(migrationBuilder, "Old", "int");
            AddKeys(migrationBuilder);
        }

        /// <summary>
        /// Guids in the order of the old numbers, made the way EF Core makes them for SQL Server: random bytes, then a count of
        /// ticks in the bytes SQL Server sorts by first. So the old rows keep their order and new ones still go after them.
        /// </summary>
        private static string OrderedGuids(string table) => $"""
            DECLARE @start bigint = DATEDIFF_BIG(microsecond, '0001-01-01', SYSUTCDATETIME()) * 10;
            WITH numbered AS (SELECT [NewId], CAST(@start + ROW_NUMBER() OVER (ORDER BY [Id]) AS binary(8)) AS [Tick] FROM [{table}])
            UPDATE numbered SET [NewId] = CAST(CAST(NEWID() AS binary(8)) + SUBSTRING([Tick], 7, 2) + SUBSTRING([Tick], 1, 6) AS uniqueidentifier);
            """;

        /// <summary>
        /// SQL Server hands out the numbers of a new IDENTITY column in no set order, so the rows are put back with numbers in the
        /// order of their Guids, which is the order they were made in.
        /// </summary>
        private static string NumberInOrder(string table) => $"""
            SELECT * INTO #rows FROM [{table}];
            DELETE FROM [{table}];
            DECLARE @columns nvarchar(max) = (
                SELECT STRING_AGG(CAST(QUOTENAME([name]) AS nvarchar(max)), N', ') FROM sys.columns
                WHERE [object_id] = OBJECT_ID(N'{table}') AND [name] <> N'OldId');
            SET IDENTITY_INSERT [{table}] ON;
            EXEC (N'INSERT INTO [{table}] ([OldId], ' + @columns + N') SELECT ROW_NUMBER() OVER (ORDER BY [Id]), ' + @columns + N' FROM #rows;');
            SET IDENTITY_INSERT [{table}] OFF;
            DROP TABLE #rows;
            """;

        private static void DropLinkKeys(MigrationBuilder migrationBuilder)
        {
            foreach (var link in Links.Where(l => l.OnDelete is not null)) migrationBuilder.DropForeignKey(name: link.ForeignKey, table: link.Table);
            foreach (var link in Links.Where(l => l.Indexed)) migrationBuilder.DropIndex(name: link.Index, table: link.Table);
            migrationBuilder.DropIndex(name: "IX_Ratings_DishId_UserId", table: "Ratings");
            migrationBuilder.DropPrimaryKey(name: "PK_AspNetUserRoles", table: "AspNetUserRoles");
            migrationBuilder.DropPrimaryKey(name: "PK_AspNetUserTokens", table: "AspNetUserTokens");
        }

        /// <summary>Puts the new columns in place of the old ones, under the old names.</summary>
        private static void Swap(MigrationBuilder migrationBuilder, string prefix, string type)
        {
            foreach (var table in Principals)
            {
                migrationBuilder.DropColumn(name: "Id", table: table);
                migrationBuilder.RenameColumn(name: prefix + "Id", table: table, newName: "Id");
            }

            foreach (var link in Links)
            {
                migrationBuilder.DropColumn(name: link.Column, table: link.Table);
                migrationBuilder.RenameColumn(name: prefix + link.Column, table: link.Table, newName: link.Column);
                if (link.Required) migrationBuilder.Sql($"ALTER TABLE [{link.Table}] ALTER COLUMN [{link.Column}] {type} NOT NULL;");
            }
        }

        private static void AddKeys(MigrationBuilder migrationBuilder)
        {
            foreach (var table in Principals) migrationBuilder.AddPrimaryKey(name: $"PK_{table}", table: table, column: "Id");
            migrationBuilder.AddPrimaryKey(name: "PK_AspNetUserRoles", table: "AspNetUserRoles", columns: ["UserId", "RoleId"]);
            migrationBuilder.AddPrimaryKey(name: "PK_AspNetUserTokens", table: "AspNetUserTokens", columns: ["UserId", "LoginProvider", "Name"]);

            foreach (var link in Links.Where(l => l.Indexed)) migrationBuilder.CreateIndex(name: link.Index, table: link.Table, column: link.Column);
            migrationBuilder.CreateIndex(
                name: "IX_Ratings_DishId_UserId", table: "Ratings", columns: ["DishId", "UserId"], unique: true, filter: "[UserId] IS NOT NULL");

            foreach (var link in Links.Where(l => l.OnDelete is not null))
            {
                migrationBuilder.AddForeignKey(
                    name: link.ForeignKey, table: link.Table, column: link.Column, principalTable: link.Principal, principalColumn: "Id",
                    onDelete: link.OnDelete.Value);
            }
        }

        /// <summary>A column that points at an account or a role. <see cref="OnDelete"/> is null when it has no foreign key.</summary>
        private sealed record Link(string Table, string Column, string Principal, bool Required, ReferentialAction? OnDelete, bool Indexed)
        {
            public string ForeignKey => $"FK_{Table}_{Principal}_{Column}";

            public string Index => $"IX_{Table}_{Column}";
        }
    }
}
