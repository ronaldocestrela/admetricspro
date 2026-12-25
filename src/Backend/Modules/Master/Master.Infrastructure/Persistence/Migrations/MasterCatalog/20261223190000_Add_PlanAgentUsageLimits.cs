using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Master.Infrastructure.Persistence.Migrations.MasterCatalog;

/// <inheritdoc />
public partial class Add_PlanAgentUsageLimits : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "MonthlyLanguageTokens",
            table: "SubscriptionPlans",
            type: "int",
            nullable: false,
            defaultValue: 50000);

        migrationBuilder.AddColumn<int>(
            name: "MonthlyImages",
            table: "SubscriptionPlans",
            type: "int",
            nullable: false,
            defaultValue: 10);

        migrationBuilder.AddColumn<int>(
            name: "MonthlyVideoSeconds",
            table: "SubscriptionPlans",
            type: "int",
            nullable: false,
            defaultValue: 60);

        migrationBuilder.AddColumn<int>(
            name: "MonthlySiteCrawls",
            table: "SubscriptionPlans",
            type: "int",
            nullable: false,
            defaultValue: 5);

        migrationBuilder.Sql(
            """
            UPDATE [SubscriptionPlans]
            SET
                [MonthlyLanguageTokens] = CASE [Tier]
                    WHEN N'Trial' THEN 50000
                    WHEN N'Starter' THEN 200000
                    WHEN N'Pro' THEN 1000000
                    WHEN N'Enterprise' THEN 2147483647
                    ELSE 50000
                END,
                [MonthlyImages] = CASE [Tier]
                    WHEN N'Trial' THEN 10
                    WHEN N'Starter' THEN 50
                    WHEN N'Pro' THEN 200
                    WHEN N'Enterprise' THEN 2147483647
                    ELSE 10
                END,
                [MonthlyVideoSeconds] = CASE [Tier]
                    WHEN N'Trial' THEN 60
                    WHEN N'Starter' THEN 300
                    WHEN N'Pro' THEN 1800
                    WHEN N'Enterprise' THEN 2147483647
                    ELSE 60
                END,
                [MonthlySiteCrawls] = CASE [Tier]
                    WHEN N'Trial' THEN 5
                    WHEN N'Starter' THEN 20
                    WHEN N'Pro' THEN 100
                    WHEN N'Enterprise' THEN 2147483647
                    ELSE 5
                END;
            """);

        migrationBuilder.AlterColumn<int>(
            name: "MonthlyLanguageTokens",
            table: "SubscriptionPlans",
            type: "int",
            nullable: false,
            oldClrType: typeof(int),
            oldType: "int",
            oldDefaultValue: 50000);

        migrationBuilder.AlterColumn<int>(
            name: "MonthlyImages",
            table: "SubscriptionPlans",
            type: "int",
            nullable: false,
            oldClrType: typeof(int),
            oldType: "int",
            oldDefaultValue: 10);

        migrationBuilder.AlterColumn<int>(
            name: "MonthlyVideoSeconds",
            table: "SubscriptionPlans",
            type: "int",
            nullable: false,
            oldClrType: typeof(int),
            oldType: "int",
            oldDefaultValue: 60);

        migrationBuilder.AlterColumn<int>(
            name: "MonthlySiteCrawls",
            table: "SubscriptionPlans",
            type: "int",
            nullable: false,
            oldClrType: typeof(int),
            oldType: "int",
            oldDefaultValue: 5);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "MonthlyLanguageTokens",
            table: "SubscriptionPlans");

        migrationBuilder.DropColumn(
            name: "MonthlyImages",
            table: "SubscriptionPlans");

        migrationBuilder.DropColumn(
            name: "MonthlyVideoSeconds",
            table: "SubscriptionPlans");

        migrationBuilder.DropColumn(
            name: "MonthlySiteCrawls",
            table: "SubscriptionPlans");
    }
}
