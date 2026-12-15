using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PulsoComercialAurora.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class ClientesReunionesPropuestas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DetallesActividad",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RegistroId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Actividad = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Orden = table.Column<int>(type: "int", nullable: false),
                    Cliente = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DetallesActividad", x => x.Id);
                    table.CheckConstraint("CK_DetallesActividad_Actividad", "[Actividad] IN ('reuniones','propuestas')");
                    table.ForeignKey(
                        name: "FK_DetallesActividad_Actividades_RegistroId",
                        column: x => x.RegistroId,
                        principalTable: "Actividades",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DetallesActividadServicios",
                columns: table => new
                {
                    DetalleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DetallesActividadServicios", x => new { x.DetalleId, x.ProductoId });
                    table.ForeignKey(
                        name: "FK_DetallesActividadServicios_DetallesActividad_DetalleId",
                        column: x => x.DetalleId,
                        principalTable: "DetallesActividad",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DetallesActividadServicios_Productos_ProductoId",
                        column: x => x.ProductoId,
                        principalTable: "Productos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DetallesActividad_RegistroId_Actividad_Orden",
                table: "DetallesActividad",
                columns: new[] { "RegistroId", "Actividad", "Orden" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DetallesActividadServicios_ProductoId",
                table: "DetallesActividadServicios",
                column: "ProductoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DetallesActividadServicios");

            migrationBuilder.DropTable(
                name: "DetallesActividad");
        }
    }
}
