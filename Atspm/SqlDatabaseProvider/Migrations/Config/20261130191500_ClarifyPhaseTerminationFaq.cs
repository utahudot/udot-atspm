#region license
// Copyright 2026 Utah Departement of Transportation
// for SqlDatabaseProvider - Utah.Udot.ATSPM.SqlDatabaseProvider.Migrations/20261130191500_ClarifyPhaseTerminationFaq.cs
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
// http://www.apache.org/licenses/LICENSE-2.
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
#endregion

using Microsoft.EntityFrameworkCore.Migrations;

namespace Utah.Udot.ATSPM.SqlDatabaseProvider.Migrations
{
    /// <inheritdoc />
    public partial class ClarifyPhaseTerminationFaq : Migration
    {
        private const string PreviousText = "Also shown are the pedestrian activations for each phase.";
        private const string UpdatedText = "The Steady Don't Walk Begins triangles show when each pedestrian signal turns steady at the end of pedestrian clearance (controller event 23).";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            ReplaceFaqText(migrationBuilder, PreviousText, UpdatedText);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            ReplaceFaqText(migrationBuilder, UpdatedText, PreviousText);
        }

        private static void ReplaceFaqText(MigrationBuilder migrationBuilder, string previousText, string updatedText)
        {
            var search = previousText.Replace("'", "''");
            var replacement = updatedText.Replace("'", "''");
            var updatedBody = $"""REPLACE(CAST([Body] AS varchar(max)), '{search}', '{replacement}')""";

            migrationBuilder.Sql($"""
                UPDATE [Faqs]
                SET [Body] = {updatedBody}
                WHERE [Id] = 9
                    AND [Body] LIKE '%{search}%'
                    AND DATALENGTH({updatedBody}) <= 8000
                """);
        }
    }
}
