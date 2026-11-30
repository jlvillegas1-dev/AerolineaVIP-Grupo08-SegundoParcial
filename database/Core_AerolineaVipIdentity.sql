USE [master]
GO

IF DB_ID(N'AerolineaVIP_Identity') IS NOT NULL
BEGIN
    ALTER DATABASE [AerolineaVIP_Identity] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE [AerolineaVIP_Identity];
END
GO

CREATE DATABASE [AerolineaVIP_Identity]
GO

USE [AerolineaVIP_Identity]
GO

/* ==========================================================
   TABLA: __EFMigrationsHistory
   ========================================================== */

CREATE TABLE [dbo].[__EFMigrationsHistory](
    [MigrationId] NVARCHAR(150) NOT NULL,
    [ProductVersion] NVARCHAR(32) NOT NULL,
    CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
)
GO

/* ==========================================================
   TABLA: AspNetRoles
   ========================================================== */

CREATE TABLE [dbo].[AspNetRoles](
    [Id] NVARCHAR(450) NOT NULL,
    [Name] NVARCHAR(256) NULL,
    [NormalizedName] NVARCHAR(256) NULL,
    [ConcurrencyStamp] NVARCHAR(MAX) NULL,
    CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
)
GO

/* ==========================================================
   TABLA: AspNetUsers
   ========================================================== */

CREATE TABLE [dbo].[AspNetUsers](
    [Id] NVARCHAR(450) NOT NULL,
    [UserName] NVARCHAR(256) NULL,
    [NormalizedUserName] NVARCHAR(256) NULL,
    [Email] NVARCHAR(256) NULL,
    [NormalizedEmail] NVARCHAR(256) NULL,
    [EmailConfirmed] BIT NOT NULL,
    [PasswordHash] NVARCHAR(MAX) NULL,
    [SecurityStamp] NVARCHAR(MAX) NULL,
    [ConcurrencyStamp] NVARCHAR(MAX) NULL,
    [PhoneNumber] NVARCHAR(MAX) NULL,
    [PhoneNumberConfirmed] BIT NOT NULL,
    [TwoFactorEnabled] BIT NOT NULL,
    [LockoutEnd] DATETIMEOFFSET(7) NULL,
    [LockoutEnabled] BIT NOT NULL,
    [AccessFailedCount] INT NOT NULL,
    CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id])
)
GO

/* ==========================================================
   TABLA: AspNetRoleClaims
   ========================================================== */

CREATE TABLE [dbo].[AspNetRoleClaims](
    [Id] INT IDENTITY(1,1) NOT NULL,
    [RoleId] NVARCHAR(450) NOT NULL,
    [ClaimType] NVARCHAR(MAX) NULL,
    [ClaimValue] NVARCHAR(MAX) NULL,
    CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId])
        REFERENCES [dbo].[AspNetRoles] ([Id])
        ON DELETE CASCADE
)
GO

/* ==========================================================
   TABLA: AspNetUserClaims
   ========================================================== */

CREATE TABLE [dbo].[AspNetUserClaims](
    [Id] INT IDENTITY(1,1) NOT NULL,
    [UserId] NVARCHAR(450) NOT NULL,
    [ClaimType] NVARCHAR(MAX) NULL,
    [ClaimValue] NVARCHAR(MAX) NULL,
    CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId])
        REFERENCES [dbo].[AspNetUsers] ([Id])
        ON DELETE CASCADE
)
GO

/* ==========================================================
   TABLA: AspNetUserLogins
   ========================================================== */

CREATE TABLE [dbo].[AspNetUserLogins](
    [LoginProvider] NVARCHAR(128) NOT NULL,
    [ProviderKey] NVARCHAR(128) NOT NULL,
    [ProviderDisplayName] NVARCHAR(MAX) NULL,
    [UserId] NVARCHAR(450) NOT NULL,
    CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
    CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId])
        REFERENCES [dbo].[AspNetUsers] ([Id])
        ON DELETE CASCADE
)
GO

/* ==========================================================
   TABLA: AspNetUserRoles
   ========================================================== */

CREATE TABLE [dbo].[AspNetUserRoles](
    [UserId] NVARCHAR(450) NOT NULL,
    [RoleId] NVARCHAR(450) NOT NULL,
    CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
    CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId])
        REFERENCES [dbo].[AspNetRoles] ([Id])
        ON DELETE CASCADE,
    CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY ([UserId])
        REFERENCES [dbo].[AspNetUsers] ([Id])
        ON DELETE CASCADE
)
GO

/* ==========================================================
   TABLA: AspNetUserTokens
   ========================================================== */

CREATE TABLE [dbo].[AspNetUserTokens](
    [UserId] NVARCHAR(450) NOT NULL,
    [LoginProvider] NVARCHAR(128) NOT NULL,
    [Name] NVARCHAR(128) NOT NULL,
    [Value] NVARCHAR(MAX) NULL,
    CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
    CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId])
        REFERENCES [dbo].[AspNetUsers] ([Id])
        ON DELETE CASCADE
)
GO

/* ==========================================================
   DATOS INICIALES
   ========================================================== */

/* Historial de migraciones */
INSERT INTO [dbo].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000000_CreateIdentitySchema', N'9.0.22');
GO

/* Roles */
INSERT INTO [dbo].[AspNetRoles] ([Id], [Name], [NormalizedName], [ConcurrencyStamp])
VALUES (N'3f6d0e10-0001-4c2a-8b01-000000000001', N'Superusuario', N'SUPERUSUARIO', N'eceb9ada-76db-4815-9017-43edccfbda69');

INSERT INTO [dbo].[AspNetRoles] ([Id], [Name], [NormalizedName], [ConcurrencyStamp])
VALUES (N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Administrador', N'ADMINISTRADOR', N'cc26ad14-24db-473b-8336-3fc5d5f68289');

INSERT INTO [dbo].[AspNetRoles] ([Id], [Name], [NormalizedName], [ConcurrencyStamp])
VALUES (N'3f6d0e10-0003-4c2a-8b01-000000000003', N'Counter', N'COUNTER', N'c18eef6e-ce2c-4a4c-a60b-b38f5c81746d');

INSERT INTO [dbo].[AspNetRoles] ([Id], [Name], [NormalizedName], [ConcurrencyStamp])
VALUES (N'3f6d0e10-0004-4c2a-8b01-000000000004', N'Cliente', N'CLIENTE', N'b1309fcb-4b77-49e1-a8a4-c6b7f5b3ee5e');

INSERT INTO [dbo].[AspNetRoles] ([Id], [Name], [NormalizedName], [ConcurrencyStamp])
VALUES (N'3f6d0e10-0005-4c2a-8b01-000000000005', N'Pasajero', N'PASAJERO', N'd0aad3a6-fe2d-466a-8cf1-4477066b7f33');

GO

/* Usuarios */
INSERT INTO [dbo].[AspNetUsers] ([Id], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount])
VALUES (N'5a9c2b30-0001-4d7e-9c01-000000000001', N'Superusuario', N'SUPERUSUARIO', N'superusuario@hotmail.com', N'SUPERUSUARIO@HOTMAIL.COM', 1, N'AQAAAAIAAYagAAAAECSXDESm0vBeYWcsHvTD4dmiZdTO/mDg65gdoOCIvIWbBqjXuA6kWhtcMvewAZGcpA==', N'MVRINPLYECSIJ7PYPCEJT6FRHI5VRRVA', N'b873622f-0626-46ac-9911-833b6052e248', NULL, 0, 0, NULL, 1, 0);

INSERT INTO [dbo].[AspNetUsers] ([Id], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount])
VALUES (N'5a9c2b30-0002-4d7e-9c01-000000000002', N'Administrador', N'ADMINISTRADOR', N'admin@hotmail.com', N'ADMIN@HOTMAIL.COM', 1, N'AQAAAAIAAYagAAAAEM9WEf2OzLSqrwncBMHcI748vjf6l+j8fE7oa5Q6GsfAJXRHivnkUO+R1uTVE7Bayg==', N'RNFV7QKCRWPV72L6ULXJEBMC5F326YKH', N'b8adaabd-3e06-4a7c-afa7-30a8a98ec29f', NULL, 0, 0, NULL, 1, 0);

INSERT INTO [dbo].[AspNetUsers] ([Id], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount])
VALUES (N'5a9c2b30-0003-4d7e-9c01-000000000003', N'Counter', N'COUNTER', N'counter@hotmail.com', N'COUNTER@HOTMAIL.COM', 1, N'AQAAAAIAAYagAAAAEFKE4nmN6bDEw9dLUzYNC10QrM1Qtrsj41oSYgHkAvCm6gOGRky9jZbOen4RD67ckA==', N'QK5WPAXQ36WFG7SSZP23Z6VW2SBILQGF', N'59f05719-fda7-473e-80cd-a7bb003739be', NULL, 0, 0, NULL, 1, 0);

INSERT INTO [dbo].[AspNetUsers] ([Id], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount])
VALUES (N'5a9c2b30-0004-4d7e-9c01-000000000004', N'Cliente', N'CLIENTE', N'cliente@hotmail.com', N'CLIENTE@HOTMAIL.COM', 1, N'AQAAAAIAAYagAAAAEB02fhJjCPFPT0a6hD4P668SpCLP5voNUUDKAjhdZ/IUt20FlLXTUUOJgm4N5lGS1w==', N'EX5CTVZ6RAXMRO5MRXVFT7JG36DQQAGC', N'7c4725cc-dfec-4ce8-b814-034a9a5e5fa7', NULL, 0, 0, NULL, 1, 0);

INSERT INTO [dbo].[AspNetUsers] ([Id], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount])
VALUES (N'5a9c2b30-0005-4d7e-9c01-000000000005', N'Pasajero', N'PASAJERO', N'pasajero@hotmail.com', N'PASAJERO@HOTMAIL.COM', 1, N'AQAAAAIAAYagAAAAEKHM+A/NcfAFNYJjY31krgkgNwnJbIQcHMtTuyH/3XxI8721FXmyNn+fq+GyhYdfsA==', N'Z7OD5Z2EW4WS27M4BCSWKLNNKUNG2OFV', N'84c8aa0b-0c47-494a-97d0-6abb7444f6ab', NULL, 0, 0, NULL, 1, 0);

INSERT INTO [dbo].[AspNetUsers] ([Id], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount])
VALUES (N'7c1e4a20-0001-4b6e-9a01-000000000001', N'mariana.cevallos', N'MARIANA.CEVALLOS', N'mariana.cevallos@ejemplo.com', N'MARIANA.CEVALLOS@EJEMPLO.COM', 1, N'AQAAAAIAAYagAAAAEJEExTic8spgTxsVHGYibmXbKhJq60zb1YZJ5ZDanDTep6CnXpsxJcowLrcZ7SrKHw==', N'Z4PYMVHLFTKYT77O5BM7LUEF6HPEWMAF', N'715319cf-2898-4ab0-9937-7a63955c54a6', N'1710000001', 0, 0, NULL, 1, 0);

INSERT INTO [dbo].[AspNetUsers] ([Id], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount])
VALUES (N'7c1e4a20-0002-4b6e-9a01-000000000002', N'carlos.andrade', N'CARLOS.ANDRADE', N'carlos.andrade@ejemplo.com', N'CARLOS.ANDRADE@EJEMPLO.COM', 1, N'AQAAAAIAAYagAAAAECBNt4HXG3oADi7Tyow4E1/bW9zsQQRBzl/WFrK8wnsh3Fw1whPbaWx8OmcDXHWbbg==', N'LJ5KZ3FK3ECY7JXHX5EHZV2L6EQJ4UP6', N'e31cdebb-04ff-4ca6-b860-80da0c8cdb5b', N'0910000008', 0, 0, NULL, 1, 0);

INSERT INTO [dbo].[AspNetUsers] ([Id], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount])
VALUES (N'7c1e4a20-0003-4b6e-9a01-000000000003', N'diego.zambrano', N'DIEGO.ZAMBRANO', N'diego.zambrano@ejemplo.com', N'DIEGO.ZAMBRANO@EJEMPLO.COM', 1, N'AQAAAAIAAYagAAAAEPF4DWmrfSt9Ee2yaVacjd/tNNljyrrxwVXWavCBt0gtMyAcA/FQgpuc83r9l8Zk5g==', N'R6X6GXTIAUP6HSBAVIMAZBVN3OC6V7WB', N'd339f972-4f77-4d31-97e8-e6d6e63132f8', N'1310000010', 0, 0, NULL, 1, 0);

INSERT INTO [dbo].[AspNetUsers] ([Id], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount])
VALUES (N'7c1e4a20-0004-4b6e-9a01-000000000004', N'gabriela.herrera', N'GABRIELA.HERRERA', N'gabriela.herrera@ejemplo.com', N'GABRIELA.HERRERA@EJEMPLO.COM', 1, N'AQAAAAIAAYagAAAAEOEp2ICmDWyLcsLhTi5A6cUAi3cYdj0BmE+jowV6V+yuDiLT2OOofb8iYzq/Pr+5Qw==', N'YBZH637SHPFY3C6FY2H2SR2PQBIE7R4H', N'df01c499-63ea-4892-ac7c-cd1fcf252fda', N'1710000011', 0, 0, NULL, 1, 0);

INSERT INTO [dbo].[AspNetUsers] ([Id], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount])
VALUES (N'7c1e4a20-0005-4b6e-9a01-000000000005', N'luis.mendoza', N'LUIS.MENDOZA', N'luis.mendoza@ejemplo.com', N'LUIS.MENDOZA@EJEMPLO.COM', 1, N'AQAAAAIAAYagAAAAEC5h9yhlSGty9z8TrcXTKbsd1zdcmRr4glyfjtwd8CBSKObPbfH6xt/4XUWm9tM6zw==', N'UST24YNYGAYWLRUVOXGBDLUN2XWAEQ3W', N'df0eed95-b430-4a91-a85f-b83706a955ee', N'1310000014', 0, 0, NULL, 1, 0);

GO

/* Roles de los usuarios */
INSERT INTO [dbo].[AspNetUserRoles] ([UserId], [RoleId])
VALUES (N'5a9c2b30-0001-4d7e-9c01-000000000001', N'3f6d0e10-0001-4c2a-8b01-000000000001');

INSERT INTO [dbo].[AspNetUserRoles] ([UserId], [RoleId])
VALUES (N'5a9c2b30-0002-4d7e-9c01-000000000002', N'3f6d0e10-0002-4c2a-8b01-000000000002');

INSERT INTO [dbo].[AspNetUserRoles] ([UserId], [RoleId])
VALUES (N'5a9c2b30-0003-4d7e-9c01-000000000003', N'3f6d0e10-0003-4c2a-8b01-000000000003');

INSERT INTO [dbo].[AspNetUserRoles] ([UserId], [RoleId])
VALUES (N'5a9c2b30-0004-4d7e-9c01-000000000004', N'3f6d0e10-0004-4c2a-8b01-000000000004');

INSERT INTO [dbo].[AspNetUserRoles] ([UserId], [RoleId])
VALUES (N'5a9c2b30-0005-4d7e-9c01-000000000005', N'3f6d0e10-0005-4c2a-8b01-000000000005');

INSERT INTO [dbo].[AspNetUserRoles] ([UserId], [RoleId])
VALUES (N'7c1e4a20-0001-4b6e-9a01-000000000001', N'3f6d0e10-0004-4c2a-8b01-000000000004');

INSERT INTO [dbo].[AspNetUserRoles] ([UserId], [RoleId])
VALUES (N'7c1e4a20-0002-4b6e-9a01-000000000002', N'3f6d0e10-0004-4c2a-8b01-000000000004');

INSERT INTO [dbo].[AspNetUserRoles] ([UserId], [RoleId])
VALUES (N'7c1e4a20-0003-4b6e-9a01-000000000003', N'3f6d0e10-0004-4c2a-8b01-000000000004');

INSERT INTO [dbo].[AspNetUserRoles] ([UserId], [RoleId])
VALUES (N'7c1e4a20-0004-4b6e-9a01-000000000004', N'3f6d0e10-0004-4c2a-8b01-000000000004');

INSERT INTO [dbo].[AspNetUserRoles] ([UserId], [RoleId])
VALUES (N'7c1e4a20-0005-4b6e-9a01-000000000005', N'3f6d0e10-0004-4c2a-8b01-000000000004');

GO

/* Permisos de los roles */
SET IDENTITY_INSERT [dbo].[AspNetRoleClaims] ON;

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (1, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Aeronaves.Ver');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (2, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Aeronaves.Crear');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (3, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Aeronaves.Actualizar');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (4, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Aeronaves.Eliminar');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (5, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Aeropuertos.Ver');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (6, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Aeropuertos.Crear');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (7, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Aeropuertos.Actualizar');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (8, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Aeropuertos.Eliminar');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (9, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Rutas.Ver');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (10, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Rutas.Crear');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (11, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Rutas.Actualizar');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (12, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Rutas.Eliminar');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (13, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Frecuencias.Ver');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (14, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Frecuencias.Crear');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (15, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Frecuencias.Actualizar');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (16, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Frecuencias.Eliminar');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (17, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Vuelos.Ver');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (18, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Vuelos.Crear');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (19, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Vuelos.Actualizar');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (20, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Vuelos.Eliminar');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (21, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Itinerarios.Ver');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (22, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Itinerarios.Crear');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (23, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Itinerarios.Actualizar');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (24, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Itinerarios.Eliminar');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (25, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Tramos.Ver');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (26, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Tramos.Crear');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (27, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Tramos.Actualizar');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (28, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Tramos.Eliminar');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (29, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Pasajeros.Ver');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (30, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Pasajeros.Crear');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (31, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Pasajeros.Actualizar');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (32, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Pasajeros.Eliminar');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (33, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Reservas.Ver');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (34, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Reservas.Crear');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (35, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Reservas.Actualizar');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (36, N'3f6d0e10-0002-4c2a-8b01-000000000002', N'Permission', N'Reservas.Eliminar');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (37, N'3f6d0e10-0003-4c2a-8b01-000000000003', N'Permission', N'Aeronaves.Ver');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (38, N'3f6d0e10-0003-4c2a-8b01-000000000003', N'Permission', N'Aeropuertos.Ver');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (39, N'3f6d0e10-0003-4c2a-8b01-000000000003', N'Permission', N'Rutas.Ver');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (40, N'3f6d0e10-0003-4c2a-8b01-000000000003', N'Permission', N'Frecuencias.Ver');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (41, N'3f6d0e10-0003-4c2a-8b01-000000000003', N'Permission', N'Vuelos.Ver');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (42, N'3f6d0e10-0003-4c2a-8b01-000000000003', N'Permission', N'Itinerarios.Ver');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (43, N'3f6d0e10-0003-4c2a-8b01-000000000003', N'Permission', N'Tramos.Ver');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (44, N'3f6d0e10-0003-4c2a-8b01-000000000003', N'Permission', N'Pasajeros.Ver');

INSERT INTO [dbo].[AspNetRoleClaims] ([Id], [RoleId], [ClaimType], [ClaimValue])
VALUES (45, N'3f6d0e10-0003-4c2a-8b01-000000000003', N'Permission', N'Reservas.Ver');

SET IDENTITY_INSERT [dbo].[AspNetRoleClaims] OFF;
GO

/* ==========================================================
   ÍNDICES
   ========================================================== */

CREATE INDEX [IX_AspNetRoleClaims_RoleId]
ON [dbo].[AspNetRoleClaims] ([RoleId])
GO

CREATE UNIQUE INDEX [RoleNameIndex]
ON [dbo].[AspNetRoles] ([NormalizedName])
WHERE [NormalizedName] IS NOT NULL
GO

CREATE INDEX [IX_AspNetUserClaims_UserId]
ON [dbo].[AspNetUserClaims] ([UserId])
GO

CREATE INDEX [IX_AspNetUserLogins_UserId]
ON [dbo].[AspNetUserLogins] ([UserId])
GO

CREATE INDEX [IX_AspNetUserRoles_RoleId]
ON [dbo].[AspNetUserRoles] ([RoleId])
GO

CREATE INDEX [EmailIndex]
ON [dbo].[AspNetUsers] ([NormalizedEmail])
GO

CREATE UNIQUE INDEX [UserNameIndex]
ON [dbo].[AspNetUsers] ([NormalizedUserName])
WHERE [NormalizedUserName] IS NOT NULL
GO
