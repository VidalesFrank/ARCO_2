Imports System.Data.OleDb
Imports ARCO.Funciones_00_Varias
Imports Excel = Microsoft.Office.Interop.Excel
Imports System.Runtime.InteropServices

Public Class Form_06_01_ResultadosMuros
    Public Shared proyecto As Proyecto = Form_00_PaginaPrincipal.proyecto

    ' Controles creados en Load:
    '  * tab "Resumen"     — una fila por muro (visión compacta)
    '  * tab "Piso a Piso" — una fila por sección (todos los muros × pisos)
    '  * checkbox "Solo no cumplen" en el MenuStrip (ToolStripControlHost, no
    '    en un Panel aparte, para no tapar los headers del TabControl).
    ' Separados del Designer para no chocar con las columnas ya pobladas allí.
    Private _gridResumen As DataGridView
    Private _gridPisoAPiso As DataGridView
    Private _chkNoCumplen As CheckBox
    Private _colFlexDI As DataGridViewTextBoxColumn
    Private _colFlexDef As DataGridViewTextBoxColumn
    ' Índice de columnas de veredicto por grilla — una fila oculta si TODAS sus
    ' celdas aquí dicen "Cumple" / "No requiere" cuando el filtro está activo.
    Private _colsChequeo As Dictionary(Of DataGridView, Integer())

    ' Columnas del diagrama de interacción y del factor definitivo, antes del
    ' Estado (Column10). Se crean a demanda y NO solo en el Load: quien abre
    ' este formulario asigna Combo_Elementos ANTES de mostrarlo, y
    ' SelectedIndexChanged corre antes del Load (NullReference del 2026-11-27).
    Private Sub AsegurarColumnasFlexo()
        If _colFlexDI IsNot Nothing Then Return
        _colFlexDI = New DataGridViewTextBoxColumn() With {.HeaderText = "C/D Diagrama Int.", .Width = 110, .ReadOnly = True}
        _colFlexDef = New DataGridViewTextBoxColumn() With {.HeaderText = "Factor definitivo", .Width = 110, .ReadOnly = True}
        ' Orden final: … ρcol/ρreq | C/D Diagrama | Factor definitivo | Estado
        Tabla_Result_Flexo.Columns.Insert(Column10.Index, _colFlexDI)
        Tabla_Result_Flexo.Columns.Insert(Column10.Index, _colFlexDef)
    End Sub

    Private Sub Combo_Elementos_SelectedIndexChanged(sender As Object, e As EventArgs) Handles Combo_Elementos.SelectedIndexChanged
        AsegurarColumnasFlexo()

        Tabla_Result_Flexo.Rows.Clear()
        Tabla_Result_Cortante.Rows.Clear()
        Tabla_Result_EB1.Rows.Clear()
        Tabla_Result_EB2.Rows.Clear()

        Dim Elemento = proyecto.Elementos.Muros.Lista_Muros.Find(Function(p) p.Label = Combo_Elementos.Text)
        Dim Seccion = proyecto.Elementos.Muros.Lista_Muros.Find(Function(p) p.Label = Combo_Elementos.Text).Lista_Secciones

        ' ------------- INSERTAR FILAS EN LAS TABLAS DE RESULTANTE A FLEXO-COMPRESIÓN
        For i = 0 To (Seccion.Count - 1) * 2 + 1
            Tabla_Result_Flexo.Rows.Add()
            Tabla_Result_EB1.Rows.Add()
            Tabla_Result_EB2.Rows.Add()
        Next

        For i = 0 To (Seccion.Count - 1) + 1
            Tabla_Result_Cortante.Rows.Add()
        Next


        ' ------------------ LLENAR TABLA DE RESULTADOS A FLEXO-COMPRESIÓN -----------
        For i = 0 To (Seccion.Count - 1) * 2 Step 2
            Tabla_Result_Flexo.Rows(i).Cells(0).Value = Seccion(i / 2).Piso
            Tabla_Result_Flexo.Rows(i).Cells(1).Value = Seccion(i / 2).fc
            Tabla_Result_Flexo.Rows(i).Cells(2).Value = Seccion(i / 2).tw_Planos
            Tabla_Result_Flexo.Rows(i).Cells(3).Value = Seccion(i / 2).Lw_Planos
            Tabla_Result_Flexo.Rows(i).Cells(4).Value = "Top"
            Tabla_Result_Flexo.Rows(i + 1).Cells(4).Value = "Bottom"


            Tabla_Result_Flexo.Rows(i).Cells(5).Value = Format(Seccion(i / 2).V_Limite_Cuantia, "##,##0.00")
            Tabla_Result_Flexo.Rows(i).Cells(6).Value = Format(Seccion(i / 2).Vu, "##,##0.00")
            Tabla_Result_Flexo.Rows(i).Cells(7).Value = Format(Seccion(i / 2).Rho_Min_L, "##,##0.00")
            Tabla_Result_Flexo.Rows(i).Cells(8).Value = Format(Seccion(i / 2).Cuantia_Top_Req, "##,##0.00")
            Tabla_Result_Flexo.Rows(i + 1).Cells(8).Value = Format(Seccion(i / 2).Cuantia_Bot_Req, "##,##0.00")
            Tabla_Result_Flexo.Rows(i).Cells(9).Value = Format(Seccion(i / 2).Cuantia_Top_Col, "##,##0.00")
            Tabla_Result_Flexo.Rows(i + 1).Cells(9).Value = Format(Seccion(i / 2).Cuantia_Bot_Col, "##,##0.00")
            ' Flexo-compresión: las dos lecturas y el factor DEFINITIVO
            ' (MurosResumenService.FactorFlexoDefinitivo). El Estado sale del
            ' definitivo, igual que en Piso a Piso, Resumen, planta y reportes.
            For Each ext In {(fila:=i, esTop:=True), (fila:=i + 1, esTop:=False)}
                Dim ff = MurosResumenService.FlexoExtremo(Seccion(i / 2), ext.esTop)
                Dim filaG = Tabla_Result_Flexo.Rows(ext.fila)
                filaG.Cells(Column9.Index).Value = TextoFactor(ff.FCuantia)
                filaG.Cells(_colFlexDI.Index).Value = TextoFactor(ff.FDI)
                filaG.Cells(_colFlexDef.Index).Value = TextoFactor(ff.FDef)
                ' Semáforo (UMBRAL_CD) en las TRES lecturas, para ver dónde cumple
                ' y dónde está bajo cada una, no solo el definitivo.
                PintarFactor(filaG.Cells(Column9.Index), ff.FCuantia)
                PintarFactor(filaG.Cells(_colFlexDI.Index), ff.FDI)
                PintarFactor(filaG.Cells(_colFlexDef.Index), ff.FDef)

                Dim tt = TooltipFlexoCelda(Seccion(i / 2), ext.esTop)
                For Each col In {Column7.Index, Column8.Index, Column9.Index, _colFlexDI.Index, _colFlexDef.Index, Column10.Index}
                    filaG.Cells(col).ToolTipText = tt
                Next

                If Double.IsNaN(ff.FDef) Then
                    filaG.Cells(Column10.Index).Value = "Sin dato"
                ElseIf Math.Round(ff.FDef, 2) >= UMBRAL_CD Then
                    filaG.Cells(Column10.Index).Value = "Cumple"
                    FuncionColorCumple(Tabla_Result_Flexo, ext.fila, Column10.Index, "Cumple")
                Else
                    filaG.Cells(Column10.Index).Value = "No cumple"
                    FuncionColorCumple(Tabla_Result_Flexo, ext.fila, Column10.Index, "No cumple")
                End If
            Next
            Seccion(i / 2).F_Flexo_Top = CSng(Math.Round(MurosResumenService.FlexoExtremo(Seccion(i / 2), True).FDef, 2))
            Seccion(i / 2).F_Flexo_Bot = CSng(Math.Round(MurosResumenService.FlexoExtremo(Seccion(i / 2), False).FDef, 2))

            ' ------------------ LLENAR TABLA DE RESULTADOS A CORTANTE -----------
            Tabla_Result_Cortante.Rows(i / 2).Cells(0).Value = Seccion(i / 2).Piso
            Tabla_Result_Cortante.Rows(i / 2).Cells(1).Value = Seccion(i / 2).fc
            Tabla_Result_Cortante.Rows(i / 2).Cells(2).Value = Format(Seccion(i / 2).tw_Planos, "##,##0.00")
            Tabla_Result_Cortante.Rows(i / 2).Cells(3).Value = Format(Seccion(i / 2).Lw_Planos, "##,##0.00")
            Tabla_Result_Cortante.Rows(i / 2).Cells(4).Value = Format(Seccion(i / 2).V_Limite_Cuantia, "##,##0.00")
            Tabla_Result_Cortante.Rows(i / 2).Cells(5).Value = Format(Seccion(i / 2).Vu, "##,##0.00")
            Tabla_Result_Cortante.Rows(i / 2).Cells(6).Value = Format(Seccion(i / 2).Rho_Min_T, "##,##0.00")
            Tabla_Result_Cortante.Rows(i / 2).Cells(7).Value = Format(Seccion(i / 2).Vc, "##,##0.00")
            Tabla_Result_Cortante.Rows(i / 2).Cells(8).Value = Format(Seccion(i / 2).Vs, "##,##0.00")
            Tabla_Result_Cortante.Rows(i / 2).Cells(9).Value = Format(Seccion(i / 2).Vn, "##,##0.00")
            Tabla_Result_Cortante.Rows(i / 2).Cells(10).Value = Format(Seccion(i / 2).F_Cortante, "##,##0.00")
            If Seccion(i / 2).F_Cortante >= UMBRAL_CD Then
                Tabla_Result_Cortante.Rows(i / 2).Cells(10).Value = "Cumple"
                FuncionColorCumple(Tabla_Result_Cortante, i / 2, 10, "Cumple")
            Else
                Tabla_Result_Cortante.Rows(i / 2).Cells(10).Value = "No cumple"
                FuncionColorCumple(Tabla_Result_Cortante, i / 2, 10, "No cumple")
            End If

            Tabla_Result_Cortante.Rows(i / 2).Cells(11).Value = Format(Seccion(i / 2).AsH_Col, "##,##0.00")
            Tabla_Result_Cortante.Rows(i / 2).Cells(12).Value = Format(Seccion(i / 2).AsH_Req_Top, "##,##0.00")
            Tabla_Result_Cortante.Rows(i / 2).Cells(13).Value = Format(Seccion(i / 2).AsH_Col / Seccion(i / 2).AsH_Req_Top, "##,##0.00")

            If (Seccion(i / 2).AsH_Col / Seccion(i / 2).AsH_Req_Top) >= UMBRAL_CD Then
                Tabla_Result_Cortante.Rows(i / 2).Cells(14).Value = "Cumple"
                FuncionColorCumple(Tabla_Result_Cortante, i / 2, 14, "Cumple")
            Else
                Tabla_Result_Cortante.Rows(i / 2).Cells(14).Value = "No cumple"
                FuncionColorCumple(Tabla_Result_Cortante, i / 2, 14, "No cumple")
            End If

            ' ------------------ LLENAR TABLA DE RESULTADOS A EB(1) -----------
            Tabla_Result_EB1.Rows(i).Cells(0).Value = Seccion(i / 2).Piso
            Tabla_Result_EB1.Rows(i).Cells(1).Value = Seccion(i / 2).fc
            Tabla_Result_EB1.Rows(i).Cells(2).Value = Format(Seccion(i / 2).tw_Planos, "##,##0.00")
            Tabla_Result_EB1.Rows(i).Cells(3).Value = Format(Seccion(i / 2).Lw_Planos, "##,##0.00")
            Tabla_Result_EB1.Rows(i).Cells(4).Value = Format(Seccion(i / 2).Esf_max, "##,##0.00")
            Tabla_Result_EB1.Rows(i + 1).Cells(4).Value = Format(Seccion(i / 2).Esf_max, "##,##0.00")
            ' σ mostrado = σ que decide el veredicto (misma fuente que c: ARCO o ETABS).
            Dim usarARCOEsf As Boolean = (proyecto.Elementos.Muros.Opt_Fuente_C_Chequeo = cMuros.eFuenteC.ARCO)
            Tabla_Result_EB1.Rows(i).Cells(5).Value = Format(MuroCService.SigmaChequeo(Seccion(i / 2), True, True, usarARCOEsf), "##,##0.00")
            Tabla_Result_EB1.Rows(i + 1).Cells(5).Value = Format(MuroCService.SigmaChequeo(Seccion(i / 2), True, False, usarARCOEsf), "##,##0.00")
            Tabla_Result_EB1.Rows(i).Cells(5).ToolTipText = TooltipSigma("I-Top", Seccion(i / 2).Esf_I_Top, Seccion(i / 2).Esf_I_Top_ARCO, Seccion(i / 2).Combo_Esf_Top)
            Tabla_Result_EB1.Rows(i + 1).Cells(5).ToolTipText = TooltipSigma("I-Bot", Seccion(i / 2).Esf_I_Bot, Seccion(i / 2).Esf_I_Bot_ARCO, Seccion(i / 2).Combo_Esf_Bot)

            Tabla_Result_EB1.Rows(i).Cells(6).Value = Seccion(i / 2).Chequeo_EB_I_Top_Esf
            Tabla_Result_EB1.Rows(i + 1).Cells(6).Value = Seccion(i / 2).Chequeo_EB_I_Bot_Esf

            If Seccion(i / 2).Chequeo_EB_I_Top_Esf = "No requiere" Then
                FuncionColorCumple(Tabla_Result_EB1, i, 6, "Cumple")
            Else
                FuncionColorCumple(Tabla_Result_EB1, i, 6, "No cumple")
            End If
            If Seccion(i / 2).Chequeo_EB_I_Bot_Esf = "No requiere" Then
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 6, "Cumple")
            Else
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 6, "No cumple")
            End If

            Tabla_Result_EB1.Rows(i).Cells(7).Value = Format(MuroCService.SigmaChequeo(Seccion(i / 2), False, True, usarARCOEsf), "##,##0.00")
            Tabla_Result_EB1.Rows(i + 1).Cells(7).Value = Format(MuroCService.SigmaChequeo(Seccion(i / 2), False, False, usarARCOEsf), "##,##0.00")
            Tabla_Result_EB1.Rows(i).Cells(7).ToolTipText = TooltipSigma("D-Top", Seccion(i / 2).Esf_D_Top, Seccion(i / 2).Esf_D_Top_ARCO, Seccion(i / 2).Combo_Esf_Top)
            Tabla_Result_EB1.Rows(i + 1).Cells(7).ToolTipText = TooltipSigma("D-Bot", Seccion(i / 2).Esf_D_Bot, Seccion(i / 2).Esf_D_Bot_ARCO, Seccion(i / 2).Combo_Esf_Bot)
            Tabla_Result_EB1.Rows(i).Cells(8).Value = Seccion(i / 2).Chequeo_EB_D_Top_Esf
            Tabla_Result_EB1.Rows(i + 1).Cells(8).Value = Seccion(i / 2).Chequeo_EB_D_Bot_Esf

            If Seccion(i / 2).Chequeo_EB_D_Top_Esf = "No requiere" Then
                FuncionColorCumple(Tabla_Result_EB1, i, 8, "Cumple")
            Else
                FuncionColorCumple(Tabla_Result_EB1, i, 8, "No cumple")
            End If
            If Seccion(i / 2).Chequeo_EB_D_Bot_Esf = "No requiere" Then
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 8, "Cumple")
            Else
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 8, "No cumple")
            End If

            Tabla_Result_EB1.Rows(i).Cells(9).Value = Format(Seccion(i / 2).C_Limite, "##,##0.00")
            Tabla_Result_EB1.Rows(i + 1).Cells(9).Value = Format(Seccion(i / 2).C_Limite, "##,##0.00")

            ' Fuente de c para el chequeo según opciones del usuario.
            Dim usarARCO As Boolean = (proyecto.Elementos.Muros.Opt_Fuente_C_Chequeo = cMuros.eFuenteC.ARCO)
            Dim fCLim As Single = If(proyecto.Elementos.Muros.Opt_Factor_CLim > 0, proyecto.Elementos.Muros.Opt_Factor_CLim, 0.9F)

            Dim sec = Seccion(i / 2)
            Dim cIT = If(usarARCO AndAlso sec.C_I_Top_ARCO > 0, sec.C_I_Top_ARCO, sec.C_I_Top)
            Dim cIB = If(usarARCO AndAlso sec.C_I_Bot_ARCO > 0, sec.C_I_Bot_ARCO, sec.C_I_Bot)
            Dim cDT = If(usarARCO AndAlso sec.C_D_Top_ARCO > 0, sec.C_D_Top_ARCO, sec.C_D_Top)
            Dim cDB = If(usarARCO AndAlso sec.C_D_Bot_ARCO > 0, sec.C_D_Bot_ARCO, sec.C_D_Bot)

            Tabla_Result_EB1.Rows(i).Cells(10).Value = Format(cIT, "##,##0.00")
            Tabla_Result_EB1.Rows(i + 1).Cells(10).Value = Format(cIB, "##,##0.00")
            Tabla_Result_EB1.Rows(i).Cells(10).ToolTipText = TooltipC("I-Top", sec.C_I_Top, sec.C_I_Top_ARCO, sec.Combo_C_I_Top, usarARCO)
            Tabla_Result_EB1.Rows(i + 1).Cells(10).ToolTipText = TooltipC("I-Bot", sec.C_I_Bot, sec.C_I_Bot_ARCO, sec.Combo_C_I_Bot, usarARCO)

            If cIT <= sec.C_Limite / fCLim Then
                Tabla_Result_EB1.Rows(i).Cells(11).Value = "No requiere"
                FuncionColorCumple(Tabla_Result_EB1, i, 11, "Cumple")
            Else
                Tabla_Result_EB1.Rows(i).Cells(11).Value = "Requiere"
                FuncionColorCumple(Tabla_Result_EB1, i, 11, "No cumple")
            End If
            If cIB <= sec.C_Limite / fCLim Then
                Tabla_Result_EB1.Rows(i + 1).Cells(11).Value = "No requiere"
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 11, "Cumple")
            Else
                Tabla_Result_EB1.Rows(i + 1).Cells(11).Value = "Requiere"
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 11, "No cumple")
            End If

            Tabla_Result_EB1.Rows(i).Cells(12).Value = Format(cDT, "##,##0.00")
            Tabla_Result_EB1.Rows(i + 1).Cells(12).Value = Format(cDB, "##,##0.00")
            Tabla_Result_EB1.Rows(i).Cells(12).ToolTipText = TooltipC("D-Top", sec.C_D_Top, sec.C_D_Top_ARCO, sec.Combo_C_D_Top, usarARCO)
            Tabla_Result_EB1.Rows(i + 1).Cells(12).ToolTipText = TooltipC("D-Bot", sec.C_D_Bot, sec.C_D_Bot_ARCO, sec.Combo_C_D_Bot, usarARCO)

            If cDT <= sec.C_Limite / fCLim Then
                Tabla_Result_EB1.Rows(i).Cells(13).Value = "No requiere"
                FuncionColorCumple(Tabla_Result_EB1, i, 13, "Cumple")
            Else
                Tabla_Result_EB1.Rows(i).Cells(13).Value = "Requiere"
                FuncionColorCumple(Tabla_Result_EB1, i, 13, "No cumple")
            End If
            If cDB <= sec.C_Limite / fCLim Then
                Tabla_Result_EB1.Rows(i + 1).Cells(13).Value = "No requiere"
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 13, "Cumple")
            Else
                Tabla_Result_EB1.Rows(i + 1).Cells(13).Value = "Requiere"
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 13, "No cumple")
            End If

            If Seccion(i / 2).Chequeo_EB_I_Top_Esf = "No requiere" And Seccion(i / 2).Chequeo_EB_I_Top_Def = "No requiere" Then
                Tabla_Result_EB1.Rows(i).Cells(14).Value = "No requiere"
                FuncionColorCumple(Tabla_Result_EB1, i, 14, "Cumple")
            ElseIf Seccion(i / 2).Chequeo_EB_I_Top_Esf = "No requiere" And Seccion(i / 2).Chequeo_EB_I_Top_Def = "Requiere" Then
                Tabla_Result_EB1.Rows(i).Cells(14).Value = "Requiere por deformaciones"
                FuncionColorCumple(Tabla_Result_EB1, i, 14, "No cumple")
            ElseIf Seccion(i / 2).Chequeo_EB_I_Top_Esf = "Requiere" And Seccion(i / 2).Chequeo_EB_I_Top_Def = "No requiere" Then
                Tabla_Result_EB1.Rows(i).Cells(14).Value = "Requiere por esfuerzos"
                FuncionColorCumple(Tabla_Result_EB1, i, 14, "No cumple")
            Else
                Tabla_Result_EB1.Rows(i).Cells(14).Value = "Requiere por ambos"
                FuncionColorCumple(Tabla_Result_EB1, i, 14, "No cumple")
            End If

            If Seccion(i / 2).Chequeo_EB_I_Bot_Esf = "No requiere" And Seccion(i / 2).Chequeo_EB_I_Bot_Def = "No requiere" Then
                Tabla_Result_EB1.Rows(i + 1).Cells(14).Value = "No requiere"
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 14, "Cumple")
            ElseIf Seccion(i / 2).Chequeo_EB_I_Bot_Esf = "No requiere" And Seccion(i / 2).Chequeo_EB_I_Bot_Def = "Requiere" Then
                Tabla_Result_EB1.Rows(i + 1).Cells(14).Value = "Requiere por deformaciones"
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 14, "No cumple")
            ElseIf Seccion(i / 2).Chequeo_EB_I_Bot_Esf = "Requiere" And Seccion(i / 2).Chequeo_EB_I_Bot_Def = "No requiere" Then
                Tabla_Result_EB1.Rows(i + 1).Cells(14).Value = "Requiere por esfuerzos"
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 14, "No cumple")
            Else
                Tabla_Result_EB1.Rows(i + 1).Cells(14).Value = "Requiere por ambos"
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 14, "No cumple")
            End If

            If Seccion(i / 2).Chequeo_EB_D_Top_Esf = "No requiere" And Seccion(i / 2).Chequeo_EB_D_Top_Def = "No requiere" Then
                Tabla_Result_EB1.Rows(i).Cells(15).Value = "No requiere"
                FuncionColorCumple(Tabla_Result_EB1, i, 15, "Cumple")
            ElseIf Seccion(i / 2).Chequeo_EB_D_Top_Esf = "No requiere" And Seccion(i / 2).Chequeo_EB_D_Top_Def = "Requiere" Then
                Tabla_Result_EB1.Rows(i).Cells(15).Value = "Requiere por deformaciones"
                FuncionColorCumple(Tabla_Result_EB1, i, 15, "No cumple")
            ElseIf Seccion(i / 2).Chequeo_EB_D_Top_Esf = "Requiere" And Seccion(i / 2).Chequeo_EB_D_Top_Def = "No requiere" Then
                Tabla_Result_EB1.Rows(i).Cells(15).Value = "Requiere por esfuerzos"
                FuncionColorCumple(Tabla_Result_EB1, i, 15, "No cumple")
            Else
                Tabla_Result_EB1.Rows(i).Cells(15).Value = "Requiere por ambos"
                FuncionColorCumple(Tabla_Result_EB1, i, 15, "No cumple")
            End If

            If Seccion(i / 2).Chequeo_EB_D_Bot_Esf = "No requiere" And Seccion(i / 2).Chequeo_EB_D_Bot_Def = "No requiere" Then
                Tabla_Result_EB1.Rows(i + 1).Cells(15).Value = "No requiere"
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 15, "Cumple")
            ElseIf Seccion(i / 2).Chequeo_EB_D_Bot_Esf = "No requiere" And Seccion(i / 2).Chequeo_EB_D_Bot_Def = "Requiere" Then
                Tabla_Result_EB1.Rows(i + 1).Cells(15).Value = "Requiere por deformaciones"
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 15, "No cumple")
            ElseIf Seccion(i / 2).Chequeo_EB_D_Bot_Esf = "Requiere" And Seccion(i / 2).Chequeo_EB_D_Bot_Def = "No requiere" Then
                Tabla_Result_EB1.Rows(i + 1).Cells(15).Value = "Requiere por esfuerzos"
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 15, "No cumple")
            Else
                Tabla_Result_EB1.Rows(i + 1).Cells(15).Value = "Requiere por ambos"
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 15, "No cumple")
            End If

            Tabla_Result_EB1.Rows(i).Cells(16).Value = Format(Seccion(i / 2).EB_I_Top.L_EB_Req, "##,##0.00")
            Tabla_Result_EB1.Rows(i + 1).Cells(16).Value = Format(Seccion(i / 2).EB_I_Bot.L_EB_Req, "##,##0.00")

            Tabla_Result_EB1.Rows(i).Cells(17).Value = Format(Seccion(i / 2).EB_I_Top.L_EB, "##,##0.00")
            Tabla_Result_EB1.Rows(i + 1).Cells(17).Value = Format(Seccion(i / 2).EB_I_Bot.L_EB, "##,##0.00")

            If Seccion(i / 2).EB_I_Top.L_EB_Req <= (Seccion(i / 2).EB_I_Top.L_EB / UMBRAL_CD) Then
                Tabla_Result_EB1.Rows(i).Cells(18).Value = "Cumple"
                FuncionColorCumple(Tabla_Result_EB1, i, 18, "Cumple")
            Else
                Tabla_Result_EB1.Rows(i).Cells(18).Value = "No cumple"
                FuncionColorCumple(Tabla_Result_EB1, i, 18, "No cumple")
            End If
            If Seccion(i / 2).EB_I_Bot.L_EB_Req <= (Seccion(i / 2).EB_I_Bot.L_EB) / UMBRAL_CD Then
                Tabla_Result_EB1.Rows(i + 1).Cells(18).Value = "Cumple"
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 18, "Cumple")
            Else
                Tabla_Result_EB1.Rows(i + 1).Cells(18).Value = "No cumple"
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 18, "No cumple")
            End If

            Tabla_Result_EB1.Rows(i).Cells(19).Value = Format(Seccion(i / 2).EB_D_Top.L_EB_Req, "##,##0.00")
            Tabla_Result_EB1.Rows(i + 1).Cells(19).Value = Format(Seccion(i / 2).EB_D_Bot.L_EB_Req, "##,##0.00")

            Tabla_Result_EB1.Rows(i).Cells(20).Value = Format(Seccion(i / 2).EB_D_Top.L_EB, "##,##0.00")
            Tabla_Result_EB1.Rows(i + 1).Cells(20).Value = Format(Seccion(i / 2).EB_D_Bot.L_EB, "##,##0.00")

            If Seccion(i / 2).EB_D_Top.L_EB_Req <= (Seccion(i / 2).EB_D_Top.L_EB) / UMBRAL_CD Then
                Tabla_Result_EB1.Rows(i).Cells(21).Value = "Cumple"
                FuncionColorCumple(Tabla_Result_EB1, i, 21, "Cumple")
            Else
                Tabla_Result_EB1.Rows(i).Cells(21).Value = "No cumple"
                FuncionColorCumple(Tabla_Result_EB1, i, 21, "No cumple")
            End If
            If Seccion(i / 2).EB_D_Bot.L_EB_Req <= (Seccion(i / 2).EB_D_Bot.L_EB) / UMBRAL_CD Then
                Tabla_Result_EB1.Rows(i + 1).Cells(21).Value = "Cumple"
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 21, "Cumple")
            Else
                Tabla_Result_EB1.Rows(i + 1).Cells(21).Value = "No cumple"
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 21, "No cumple")
            End If

            Tabla_Result_EB1.Rows(i).Cells(22).Value = Format(Seccion(i / 2).EB_I_Top.Cuantia_L, "##,##0.00")
            Tabla_Result_EB1.Rows(i + 1).Cells(22).Value = Format(Seccion(i / 2).EB_I_Bot.Cuantia_L, "##,##0.00")

            If Seccion(i / 2).Req_EB_I_Top_Esp = False Then
                If Seccion(i / 2).Req_EB_I_Top_NoEsp = False Then
                    Tabla_Result_EB1.Rows(i).Cells(23).Value = "No requiere"
                    FuncionColorCumple(Tabla_Result_EB1, i, 23, "Cumple")
                Else
                    Tabla_Result_EB1.Rows(i).Cells(23).Value = "Requiere"
                    FuncionColorCumple(Tabla_Result_EB1, i, 23, "No cumple")
                End If
            Else
                Tabla_Result_EB1.Rows(i).Cells(23).Value = "Rev. EB Especial"
                FuncionColorCumple(Tabla_Result_EB1, i, 23, "Cumple")
            End If

            If Seccion(i / 2).Req_EB_I_Bot_Esp = False Then
                If Seccion(i / 2).Req_EB_I_Bot_NoEsp = False Then
                    Tabla_Result_EB1.Rows(i + 1).Cells(23).Value = "No requiere"
                    FuncionColorCumple(Tabla_Result_EB1, i + 1, 23, "Cumple")
                Else
                    Tabla_Result_EB1.Rows(i + 1).Cells(23).Value = "Requiere"
                    FuncionColorCumple(Tabla_Result_EB1, i + 1, 23, "No cumple")
                End If
            Else
                Tabla_Result_EB1.Rows(i + 1).Cells(23).Value = "Rev. EB Especial"
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 23, "Cumple")
            End If

            Tabla_Result_EB1.Rows(i).Cells(24).Value = Format(Seccion(i / 2).EB_D_Top.Cuantia_L, "##,##0.00")
            Tabla_Result_EB1.Rows(i + 1).Cells(24).Value = Format(Seccion(i / 2).EB_D_Bot.Cuantia_L, "##,##0.00")
            If Seccion(i / 2).Req_EB_D_Top_Esp = False Then
                If Seccion(i / 2).Req_EB_D_Top_NoEsp = False Then
                    Tabla_Result_EB1.Rows(i).Cells(25).Value = "No requiere"
                    FuncionColorCumple(Tabla_Result_EB1, i, 25, "Cumple")
                Else
                    Tabla_Result_EB1.Rows(i).Cells(25).Value = "Requiere"
                    FuncionColorCumple(Tabla_Result_EB1, i, 25, "No cumple")
                End If
            Else
                Tabla_Result_EB1.Rows(i).Cells(25).Value = "Rev. EB Especial"
                FuncionColorCumple(Tabla_Result_EB1, i, 25, "Cumple")
            End If
            If Seccion(i / 2).Req_EB_D_Bot_Esp = False Then
                If Seccion(i / 2).Req_EB_D_Bot_NoEsp = False Then
                    Tabla_Result_EB1.Rows(i + 1).Cells(25).Value = "No requiere"
                    FuncionColorCumple(Tabla_Result_EB1, i + 1, 25, "Cumple")
                Else
                    Tabla_Result_EB1.Rows(i + 1).Cells(25).Value = "Requiere"
                    FuncionColorCumple(Tabla_Result_EB1, i + 1, 25, "No cumple")
                End If
            Else
                Tabla_Result_EB1.Rows(i + 1).Cells(25).Value = "Rev. EB Especial"
                FuncionColorCumple(Tabla_Result_EB1, i + 1, 25, "Cumple")
            End If

            ' ------------------ LLENAR TABLA DE RESULTADOS A EB(2) -----------
            Tabla_Result_EB2.Rows(i).Cells(0).Value = Seccion(i / 2).Piso
            Tabla_Result_EB2.Rows(i).Cells(1).Value = Seccion(i / 2).fc
            Tabla_Result_EB2.Rows(i).Cells(2).Value = Format(Seccion(i / 2).tw_Planos, "##,##0.00")
            Tabla_Result_EB2.Rows(i).Cells(3).Value = Format(Seccion(i / 2).Lw_Planos, "##,##0.00")

            Tabla_Result_EB2.Rows(i).Cells(4).Value = Seccion(i / 2).EB_I_Top.Tipo_EB_Req
            Tabla_Result_EB2.Rows(i + 1).Cells(4).Value = Seccion(i / 2).EB_I_Bot.Tipo_EB_Req

            Tabla_Result_EB2.Rows(i).Cells(5).Value = Seccion(i / 2).EB_I_Top.Tipo_EB_Col
            Tabla_Result_EB2.Rows(i + 1).Cells(5).Value = Seccion(i / 2).EB_I_Bot.Tipo_EB_Col

            Tabla_Result_EB2.Rows(i).Cells(6).Value = Format(Seccion(i / 2).EB_I_Top.RefH_Req, "##,##0.00")
            Tabla_Result_EB2.Rows(i).Cells(7).Value = Format(Seccion(i / 2).EB_I_Top.RefH.Acero_T, "##,##0.00")
            Tabla_Result_EB2.Rows(i + 1).Cells(6).Value = Format(Seccion(i / 2).EB_I_Bot.RefH_Req, "##,##0.00")
            Tabla_Result_EB2.Rows(i + 1).Cells(7).Value = Format(Seccion(i / 2).EB_I_Bot.RefH.Acero_T, "##,##0.00")


            If Seccion(i / 2).EB_I_Top.RefH_Req * UMBRAL_CD <= Seccion(i / 2).EB_I_Top.RefH.Acero_T Then
                Tabla_Result_EB2.Rows(i).Cells(8).Value = "Cumple"
                FuncionColorCumple(Tabla_Result_EB2, i, 8, "Cumple")
            Else
                Tabla_Result_EB2.Rows(i).Cells(8).Value = "No cumple"
                FuncionColorCumple(Tabla_Result_EB2, i, 8, "No cumple")
            End If
            If Seccion(i / 2).EB_I_Bot.RefH_Req * UMBRAL_CD <= Seccion(i / 2).EB_I_Bot.RefH.Acero_T Then
                Tabla_Result_EB2.Rows(i + 1).Cells(8).Value = "Cumple"
                FuncionColorCumple(Tabla_Result_EB2, i + 1, 8, "Cumple")
            Else
                Tabla_Result_EB2.Rows(i + 1).Cells(8).Value = "No cumple"
                FuncionColorCumple(Tabla_Result_EB2, i + 1, 8, "No cumple")
            End If

            Tabla_Result_EB2.Rows(i).Cells(10).Value = Seccion(i / 2).EB_D_Top.Tipo_EB_Req
            Tabla_Result_EB2.Rows(i + 1).Cells(10).Value = Seccion(i / 2).EB_D_Bot.Tipo_EB_Req

            Tabla_Result_EB2.Rows(i).Cells(11).Value = Seccion(i / 2).EB_D_Top.Tipo_EB_Col
            Tabla_Result_EB2.Rows(i + 1).Cells(11).Value = Seccion(i / 2).EB_D_Bot.Tipo_EB_Col

            Tabla_Result_EB2.Rows(i).Cells(12).Value = Format(Seccion(i / 2).EB_D_Top.RefH_Req, "##,##0.00")
            Tabla_Result_EB2.Rows(i).Cells(13).Value = Format(Seccion(i / 2).EB_D_Top.RefH.Acero_T, "##,##0.00")
            Tabla_Result_EB2.Rows(i + 1).Cells(12).Value = Format(Seccion(i / 2).EB_D_Bot.RefH_Req, "##,##0.00")
            Tabla_Result_EB2.Rows(i + 1).Cells(13).Value = Format(Seccion(i / 2).EB_D_Bot.RefH.Acero_T, "##,##0.00")

            If Seccion(i / 2).EB_D_Top.RefH_Req * UMBRAL_CD <= Seccion(i / 2).EB_D_Top.RefH.Acero_T Then
                Tabla_Result_EB2.Rows(i).Cells(14).Value = "Cumple"
                FuncionColorCumple(Tabla_Result_EB2, i, 14, "Cumple")
            Else
                Tabla_Result_EB2.Rows(i).Cells(14).Value = "No cumple"
                FuncionColorCumple(Tabla_Result_EB2, i, 14, "No cumple")
            End If
            If Seccion(i / 2).EB_D_Bot.RefH_Req * UMBRAL_CD <= Seccion(i / 2).EB_D_Bot.RefH.Acero_T Then
                Tabla_Result_EB2.Rows(i + 1).Cells(14).Value = "Cumple"
                FuncionColorCumple(Tabla_Result_EB2, i + 1, 14, "Cumple")
            Else
                Tabla_Result_EB2.Rows(i + 1).Cells(14).Value = "No cumple"
                FuncionColorCumple(Tabla_Result_EB2, i + 1, 14, "No cumple")
            End If

        Next

        Tabla_Result_EB2.Rows(0).Cells(15).Value = Elemento.LV_EB_I_Req_Def
        Tabla_Result_EB2.Rows(0).Cells(16).Value = Elemento.LV_EB_I_Req_Esf
        Tabla_Result_EB2.Rows(0).Cells(17).Value = Elemento.LV_EB_I_Col_Esp
        'Tabla_Result_EB2.Rows(0).Cells(17).Value = Math.Max(Elemento.LV_EB_I_Col_Esp, Elemento.LV_EB_I_Col_NoEsp)

        If Math.Max(Elemento.LV_EB_I_Req_Def, Elemento.LV_EB_I_Req_Esf) <= Elemento.LV_EB_I_Col_Esp Then
            Tabla_Result_EB2.Rows(0).Cells(18).Value = "Cumple"
            FuncionColorCumple(Tabla_Result_EB2, 0, 18, "Cumple")
        Else
            Tabla_Result_EB2.Rows(0).Cells(18).Value = "Revisar"
            FuncionColorCumple(Tabla_Result_EB2, 0, 18, "No cumple")
        End If

        Tabla_Result_EB2.Rows(0).Cells(19).Value = Elemento.LV_EB_D_Req_Def
        Tabla_Result_EB2.Rows(0).Cells(20).Value = Elemento.LV_EB_D_Req_Esf
        Tabla_Result_EB2.Rows(0).Cells(21).Value = Elemento.LV_EB_D_Col_Esp
        'Tabla_Result_EB2.Rows(0).Cells(21).Value = Math.Max(Elemento.LV_EB_D_Col_Esp, Elemento.LV_EB_D_Col_NoEsp)

        If Math.Max(Elemento.LV_EB_D_Req_Def, Elemento.LV_EB_D_Req_Esf) <= Elemento.LV_EB_D_Col_Esp Then
            Tabla_Result_EB2.Rows(0).Cells(22).Value = "Cumple"
            FuncionColorCumple(Tabla_Result_EB2, 0, 22, "Cumple")
        Else
            Tabla_Result_EB2.Rows(0).Cells(22).Value = "Revisar"
            FuncionColorCumple(Tabla_Result_EB2, 0, 22, "No cumple")
        End If

        AplicarFiltroNoCumplen()
    End Sub

    Private Sub ResultadosAExcelToolStripMenuItem1_Click(sender As Object, e As EventArgs) Handles ResultadosAExcelToolStripMenuItem1.Click

        Me.Cursor = Cursors.WaitCursor

        Dim P As Single = 2

        Dim Archivo As String = "RevisiónMuros"
        Dim connection As String = "Provider=sqloledb;Data Source==miServidor;Initial Catalog=bdd_Web;User Id=web;Password="
        Dim conexion As New OleDbConnection(connection)

        Dim Color_Interior As Color = Color.FromArgb(200, 200, 200)
        Dim appXL As Excel.Application = Nothing
        Dim wbXL As Excel.Workbook = Nothing
        Dim Hoja_Resultados As Excel.Worksheet = Nothing
        Try
        appXL = New Excel.Application
        wbXL = appXL.Workbooks.Add()

        Hoja_Resultados = wbXL.Sheets("Hoja1")
        Hoja_Resultados.PageSetup.Application.ActiveWindow.DisplayGridlines = False

        Hoja_Resultados.Name = "Revisión de Capacidad"

        Hoja_Resultados.Range("A1:V1").Interior.Color = Color_Interior
        Hoja_Resultados.Range("A1:V10000").Font.Name = "Arial"
        Hoja_Resultados.Range("A1:V1").Font.Bold = True
        Hoja_Resultados.Range("A1:V1").Font.Size = 11
        Hoja_Resultados.Range("A2:V10000").Font.Size = 10
        Hoja_Resultados.Range("A1:V100").HorizontalAlignment = Excel.XlVAlign.xlVAlignCenter
        Hoja_Resultados.Range("A1:V10000").VerticalAlignment = Excel.XlVAlign.xlVAlignCenter
        Hoja_Resultados.Range("A:V").ColumnWidth = 13

        Hoja_Resultados.Cells(1, 1) = "Nombre Muro - REV"
        Hoja_Resultados.Cells(1, 2) = "Nombre Muro - DIS"
        Hoja_Resultados.Cells(1, 3) = "Lw (m)"
        Hoja_Resultados.Cells(1, 4) = "tw (m)"

        Hoja_Resultados.Cells(1, 5) = "Cuantía Req"
        Hoja_Resultados.Cells(1, 6) = "Cuantía Col"
        Hoja_Resultados.Cells(1, 7) = "Cuantia Col/Req"

        Hoja_Resultados.Cells(1, 9) = "Av Req (mm2/m)"
        Hoja_Resultados.Cells(1, 10) = "Av Col (mm2/m)"
        Hoja_Resultados.Cells(1, 11) = "Av Col/Req"

        Hoja_Resultados.Cells(1, 13) = "Chequeo EB"
        Hoja_Resultados.Cells(1, 14) = "LH Req (m)"
        Hoja_Resultados.Cells(1, 15) = "LH Col (m)"
        Hoja_Resultados.Cells(1, 16) = "Chequeo LH"

        Hoja_Resultados.Cells(1, 17) = "LV Req (m)"
        Hoja_Resultados.Cells(1, 18) = "LV Col (m)"
        Hoja_Resultados.Cells(1, 19) = "Chequeo LV"

        Hoja_Resultados.Cells(1, 20) = "AshReq (mm2)"
        Hoja_Resultados.Cells(1, 21) = "AshCol (mm2)"
        Hoja_Resultados.Cells(1, 22) = "Chequeo Ash"

        Dim g As Integer = 3
        Dim R_Ash_Min As Single = 1
        Dim Fc_Max As Single = 35

        For i = 0 To proyecto.Elementos.Muros.Lista_Muros.Count - 1

            Dim Muro = proyecto.Elementos.Muros.Lista_Muros(i)

            Hoja_Resultados.Cells(2 + i, 1) = Muro.Name
            Hoja_Resultados.Cells(2 + i, 2) = Muro.Label
            Hoja_Resultados.Cells(2 + i, 3) = Muro.Lw.ToString("0.00")
            Hoja_Resultados.Cells(2 + i, 4) = Muro.tw.ToString("0.00")

            Dim F_Flexo As Single = 100
            Dim Cuantia_Col As Single
            Dim Cuantia_Req As Single

            Dim F_Av As Single = 100
            Dim Av_Req As Single
            Dim Av_Col As Single

            For j = 0 To Muro.Lista_Secciones.Count - 1
                Dim Tramo_I = Muro.Lista_Secciones(j)

                If Math.Min(Tramo_I.F_Flexo_Top, Tramo_I.F_Flexo_Bot) < F_Flexo Then
                    F_Flexo = Math.Min(Tramo_I.Cuantia_Top_Col / Tramo_I.Cuantia_Top_Req, Tramo_I.Cuantia_Bot_Col / Tramo_I.Cuantia_Bot_Req)
                    Cuantia_Col = Tramo_I.Cuantia_Bot_Col
                    Cuantia_Req = Tramo_I.Cuantia_Bot_Req
                End If

                If (Tramo_I.AsH_Col / Tramo_I.AsH_Req_Top) < F_Av Then
                    F_Av = Tramo_I.AsH_Col / Tramo_I.AsH_Req_Top
                    Av_Req = Tramo_I.AsH_Req_Top
                    Av_Col = Tramo_I.AsH_Col
                End If
            Next

            Dim listaSecciones As List(Of SeccionMuro) = Muro.Lista_Secciones
            Dim seccion_P01 As SeccionMuro = listaSecciones.OrderBy(Function(seccion) seccion.Altura).First()

            Dim LEB_Col As Single
            Dim LEB_Req As Single

            If seccion_P01.EB_I_Bot.L_EB_Req > 0 And seccion_P01.EB_D_Bot.L_EB_Req > 0 Then
                If (seccion_P01.EB_I_Bot.L_EB / seccion_P01.EB_I_Bot.L_EB_Req) > (seccion_P01.EB_D_Bot.L_EB / seccion_P01.EB_D_Bot.L_EB_Req) Then
                    LEB_Col = seccion_P01.EB_D_Bot.L_EB
                    LEB_Req = seccion_P01.EB_D_Bot.L_EB_Req
                Else
                    LEB_Col = seccion_P01.EB_I_Bot.L_EB
                    LEB_Req = seccion_P01.EB_I_Bot.L_EB_Req
                End If
            Else
                LEB_Req = 0
                LEB_Col = Math.Max(seccion_P01.EB_I_Bot.L_EB, seccion_P01.EB_D_Bot.L_EB)
            End If

            Dim LH_Req As Single = LEB_Req
            Dim LH_Col As Single = LEB_Col

            Dim LV_Req As Single
            Dim LV_Col As Single

            If Muro.LV_EB_I_Col_Esp > Muro.LV_EB_D_Col_Esp Then
                LV_Col = Muro.LV_EB_I_Col_Esp
                LV_Req = Math.Max(Muro.LV_EB_I_Req_Esf, Muro.LV_EB_I_Req_Def)
            Else
                LV_Col = Muro.LV_EB_D_Col_Esp
                LV_Req = Math.Max(Muro.LV_EB_D_Req_Esf, Muro.LV_EB_D_Req_Def)
            End If

            Dim Ash_Req As Single = seccion_P01.EB_I_Bot.RefH_Req
            Dim Ash_Col As Single = seccion_P01.EB_I_Bot.RefH.Acero_T

            If seccion_P01.EB_I_Bot.RefH_Req < seccion_P01.EB_D_Bot.RefH_Req Then
                Ash_Req = seccion_P01.EB_D_Bot.RefH_Req
                Ash_Col = seccion_P01.EB_D_Bot.RefH.Acero_T
            End If

            '========== Llenar info a flexocompresión ============
            Hoja_Resultados.Cells(2 + i, 5) = Convert.ToString(Math.Round(Cuantia_Req, 2) & " %")
            Hoja_Resultados.Cells(2 + i, 6) = Convert.ToString(Math.Round(Cuantia_Col, 2) & " %")
            Hoja_Resultados.Cells(2 + i, 7) = Math.Round(F_Flexo, 2).ToString("0.00")

            If F_Flexo < UMBRAL_CD Then
                Hoja_Resultados.Range("G" & 2 + i).Font.Color = Color.FromArgb(156, 0, 6)
                Hoja_Resultados.Range("G" & 2 + i).Interior.Color = Color.FromArgb(255, 199, 206)
            Else
                Hoja_Resultados.Range("G" & 2 + i).Font.Color = Color.FromArgb(0, 97, 0)
                Hoja_Resultados.Range("G" & 2 + i).Interior.Color = Color.FromArgb(198, 239, 206)
            End If

            Hoja_Resultados.Range("H" & 2 + i).Interior.Color = Color_Interior

            '========== Llenar info a Cortante ============
            Hoja_Resultados.Cells(2 + i, 9) = Av_Req.ToString("0.00")
            Hoja_Resultados.Cells(2 + i, 10) = Av_Col.ToString("0.00")
            Hoja_Resultados.Cells(2 + i, 11) = F_Av.ToString("0.00")

            If F_Av < UMBRAL_CD Then
                Hoja_Resultados.Range("K" & 2 + i).Font.Color = Color.FromArgb(156, 0, 6)
                Hoja_Resultados.Range("K" & 2 + i).Interior.Color = Color.FromArgb(255, 199, 206)
            Else
                Hoja_Resultados.Range("K" & 2 + i).Font.Color = Color.FromArgb(0, 97, 0)
                Hoja_Resultados.Range("K" & 2 + i).Interior.Color = Color.FromArgb(198, 239, 206)
            End If

            Hoja_Resultados.Range("L" & 2 + i).Interior.Color = Color_Interior

            '======= Llenar info de EB =======
            Dim Tramo = seccion_P01
            If Tramo.Chequeo_EB_I_Top_Esf = "No requiere" And
                    Tramo.Chequeo_EB_D_Top_Esf = "No requiere" And
                    Tramo.Chequeo_EB_I_Bot_Esf = "No requiere" And
                    Tramo.Chequeo_EB_D_Bot_Esf = "No requiere" And
                    Tramo.Chequeo_EB_I_Top_Def = "No requiere" And
                    Tramo.Chequeo_EB_I_Bot_Def = "No requiere" And
                    Tramo.Chequeo_EB_D_Top_Def = "No requiere" And
                    Tramo.Chequeo_EB_D_Bot_Def = "No requiere" Then

                Hoja_Resultados.Cells(2 + i, 13) = "No requiere"

            ElseIf (Tramo.Chequeo_EB_I_Bot_Esf = "Requiere" And Tramo.Chequeo_EB_I_Bot_Def = "Requiere") Or
                    (Tramo.Chequeo_EB_D_Bot_Esf = "Requiere" And Tramo.Chequeo_EB_D_Bot_Def = "Requiere") Then

                Hoja_Resultados.Cells(2 + i, 13) = "Requiere por ambos"

            ElseIf (Tramo.Chequeo_EB_I_Bot_Esf = "Requiere" And Tramo.Chequeo_EB_I_Bot_Def = "No requiere") Or
                    (Tramo.Chequeo_EB_D_Bot_Esf = "Requiere" And Tramo.Chequeo_EB_D_Bot_Def = "No requiere") Then

                Hoja_Resultados.Cells(2 + i, 13) = "Requiere por esfuerzos"

            ElseIf (Tramo.Chequeo_EB_I_Bot_Esf = "No requiere" And Tramo.Chequeo_EB_I_Bot_Def = "Requiere") Or
                    (Tramo.Chequeo_EB_D_Bot_Esf = "No requiere" And Tramo.Chequeo_EB_D_Bot_Def = "Requiere") Then

                Hoja_Resultados.Cells(2 + i, 13) = "Requiere por deformaciones"
            End If

            Hoja_Resultados.Cells(2 + i, 14) = LEB_Req.ToString("0.00")
            Hoja_Resultados.Cells(2 + i, 15) = LEB_Col.ToString("0.00")
            If LEB_Col > UMBRAL_CD * LEB_Req Then
                Hoja_Resultados.Cells(2 + i, 16) = "Cumple"
                Hoja_Resultados.Range("P" & 2 + i).Font.Color = Color.FromArgb(0, 97, 0)
                Hoja_Resultados.Range("P" & 2 + i).Interior.Color = Color.FromArgb(198, 239, 206)
            Else
                Hoja_Resultados.Cells(2 + i, 16) = "No cumple"
                Hoja_Resultados.Range("P" & 2 + i).Font.Color = Color.FromArgb(156, 0, 6)
                Hoja_Resultados.Range("P" & 2 + i).Interior.Color = Color.FromArgb(255, 199, 206)
            End If

            Hoja_Resultados.Cells(2 + i, 17) = LV_Req.ToString("0.00")
            Hoja_Resultados.Cells(2 + i, 18) = LV_Col.ToString("0.00")
            If LEB_Col > UMBRAL_CD * LEB_Req Then
                Hoja_Resultados.Cells(2 + i, 19) = "Cumple"
                Hoja_Resultados.Range("S" & 2 + i).Font.Color = Color.FromArgb(0, 97, 0)
                Hoja_Resultados.Range("S" & 2 + i).Interior.Color = Color.FromArgb(198, 239, 206)
            Else
                Hoja_Resultados.Cells(2 + i, 19) = "No cumple"
                Hoja_Resultados.Range("S" & 2 + i).Font.Color = Color.FromArgb(156, 0, 6)
                Hoja_Resultados.Range("S" & 2 + i).Interior.Color = Color.FromArgb(255, 199, 206)
            End If

            Hoja_Resultados.Cells(2 + i, 20) = Ash_Req.ToString("0.00")
            Hoja_Resultados.Cells(2 + i, 21) = Ash_Col.ToString("0.00")
            If Ash_Col > UMBRAL_CD * Ash_Req Then
                Hoja_Resultados.Cells(2 + i, 22) = "Cumple"
                Hoja_Resultados.Range("V" & 2 + i).Font.Color = Color.FromArgb(0, 97, 0)
                Hoja_Resultados.Range("V" & 2 + i).Interior.Color = Color.FromArgb(198, 239, 206)
            Else
                Hoja_Resultados.Cells(2 + i, 22) = "No cumple"
                Hoja_Resultados.Range("V" & 2 + i).Font.Color = Color.FromArgb(156, 0, 6)
                Hoja_Resultados.Range("V" & 2 + i).Interior.Color = Color.FromArgb(255, 199, 206)
            End If
        Next

        Dim saveFileDialog1 As New SaveFileDialog()
        saveFileDialog1.Title = "Guardar documento Excel"
        saveFileDialog1.Filter = "Excel File|*.xlsx"
        saveFileDialog1.FileName = Convert.ToString(Archivo & "_Proyecto - " & PagInfoGeneral.NameProject.Text)
        saveFileDialog1.ShowDialog()
        wbXL.SaveAs(saveFileDialog1.FileName)
        appXL.Workbooks.Close()
        appXL.Quit()
        System.Diagnostics.Process.Start(saveFileDialog1.FileName)
        Catch ex As Exception
            Logger.Error(ex, "Form_06_01_ResultadosMuros", "Error al exportar a Excel")
            MessageBox.Show("Error al exportar los datos a excel.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            ExcelExportService.CerrarYLiberar(appXL, wbXL, Hoja_Resultados)
            conexion.Close()
            Cursor = Cursors.Arrow
        End Try


    End Sub

    ''' <summary>
    ''' Texto del aviso al exportar: cuántos muros salieron y cuáles quedaron
    ''' fuera por no tener refuerzo guardado. Lista hasta 15 nombres.
    ''' </summary>
    Private Shared Function AvisoMurosSinCalcular(nExportados As Integer, sinCalcular As List(Of Muro)) As String
        Const MAX_LISTA As Integer = 15
        Dim total = nExportados + sinCalcular.Count
        Dim nombres = sinCalcular.Take(MAX_LISTA).Select(Function(m) "  • " & m.Label)
        Dim texto = $"Se exportaron {nExportados} de {total} muros." & vbCrLf &
                    $"{sinCalcular.Count} no tienen refuerzo asignado y no se incluyeron:" & vbCrLf & vbCrLf &
                    String.Join(vbCrLf, nombres)
        If sinCalcular.Count > MAX_LISTA Then texto &= vbCrLf & $"  … y {sinCalcular.Count - MAX_LISTA} más."
        Return texto & vbCrLf & vbCrLf & "Asígneles refuerzo en Info Muros para incluirlos en el reporte."
    End Function

    Private Sub ToolStripMenuItem1_Click(sender As Object, e As EventArgs) Handles ToolStripMenuItem1.Click

        Dim murosCalculados = MurosResumenService.MurosCalculados(proyecto.Elementos.Muros.Lista_Muros)
        Dim murosSinCalcular = proyecto.Elementos.Muros.Lista_Muros.Where(Function(m) m IsNot Nothing AndAlso Not m.Ref_Modificado_Muros).ToList()

        If murosCalculados.Count = 0 Then
            MessageBox.Show("No hay muros calculados para exportar." & vbCrLf &
                            "Asigne refuerzo a los muros en Info Muros.",
                            "Reporte Completo", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        Me.Cursor = Cursors.WaitCursor

        Dim P As Single = 2

        Dim Archivo As String = "RevisiónMuros"
        Dim connection As String = "Provider=sqloledb;Data Source==miServidor;Initial Catalog=bdd_Web;User Id=web;Password="
        Dim conexion As New OleDbConnection(connection)

        Dim Color_Interior As Color = Color.FromArgb(200, 200, 200)
        Dim appXL As Excel.Application = Nothing
        Dim wbXL As Excel.Workbook = Nothing
        Dim Hoja_Resultados As Excel.Worksheet = Nothing
        Try
        appXL = New Excel.Application
        wbXL = appXL.Workbooks.Add()

        Hoja_Resultados = wbXL.Sheets("Hoja1")
        Hoja_Resultados.PageSetup.Application.ActiveWindow.DisplayGridlines = False

        Hoja_Resultados.Name = "Revisión de Capacidad"

        ' ── Columnas ──────────────────────────────────────────────────────────
        ' Índices calculados (no letras fijas): agregar una columna en un bloque
        ' corre los siguientes sin descuadrar formatos ni colores.
        Const Col_Flexo As Integer = 4
        Const N_Flexo As Integer = 5        ' As Col, ρ Col, As Req, ρ Req, C/D
        Const Col_Cortante As Integer = Col_Flexo + N_Flexo
        Const N_Cortante As Integer = 3
        Const Col_EB As Integer = Col_Cortante + N_Cortante
        Const N_EB As Integer = 17
        Const Col_Ultima As Integer = Col_EB + N_EB - 1

        Dim Celda = Function(fila As Integer, col As Integer) DirectCast(Hoja_Resultados.Cells(fila, col), Excel.Range)
        Dim Rango = Function(f1 As Integer, c1 As Integer, f2 As Integer, c2 As Integer) Hoja_Resultados.Range(Celda(f1, c1), Celda(f2, c2))

        Dim ColorOKFondo As Color = Color.FromArgb(198, 239, 206)
        Dim ColorOKTexto As Color = Color.FromArgb(0, 97, 0)
        Dim ColorMalFondo As Color = Color.FromArgb(255, 199, 206)
        Dim ColorMalTexto As Color = Color.FromArgb(156, 0, 6)
        ' Factor colocado/requerido con semáforo. NaN o Infinity (sin requerido)
        ' se escribe "-" sin color: Interop los volcaría como texto basura y
        ' pintarlos afirmaría un veredicto que no se calculó.
        Dim EscribirFactor = Sub(c As Excel.Range, f As Double)
                                 If Double.IsNaN(f) OrElse Double.IsInfinity(f) Then
                                     c.Value = "-"
                                     Return
                                 End If
                                 c.Value = Math.Round(f, 2)
                                 Dim cumple = f >= UMBRAL_CD
                                 c.Font.Color = If(cumple, ColorOKTexto, ColorMalTexto)
                                 c.Interior.Color = If(cumple, ColorOKFondo, ColorMalFondo)
                             End Sub
        Dim EscribirChequeo = Sub(c As Excel.Range, cumple As Boolean)
                                  c.Value = If(cumple, "Cumple", "No cumple")
                                  c.Interior.Color = If(cumple, ColorOKFondo, ColorMalFondo)
                              End Sub

        Rango(1, 1, 2, 1).MergeCells = True
        Rango(1, 2, 2, 2).MergeCells = True
        Rango(1, 3, 2, 3).MergeCells = True
        Rango(1, 1, 2, Col_Ultima).Interior.Color = Color_Interior
        Rango(1, 1, 10000, Col_Ultima).Font.Name = "Arial"
        Rango(1, 1, 2, Col_Ultima).Font.Bold = True
        Rango(1, 1, 2, Col_Ultima).Font.Size = 11
        Rango(3, 1, 10000, Col_Ultima).Font.Size = 10
        Rango(1, 1, 10000, Col_Ultima).HorizontalAlignment = Excel.XlVAlign.xlVAlignCenter
        Rango(1, 1, 10000, Col_Ultima).VerticalAlignment = Excel.XlVAlign.xlVAlignCenter
        Rango(1, 1, 1, Col_Ultima).EntireColumn.ColumnWidth = 15

        Hoja_Resultados.Cells(1, 1) = "Nombre Muro - REV"
        Hoja_Resultados.Cells(1, 2) = "Nombre Muro - DIS"
        Hoja_Resultados.Cells(1, 3) = "Piso"

        Hoja_Resultados.Cells(1, Col_Flexo) = "Flexo-Compresión"
        Hoja_Resultados.Cells(2, Col_Flexo) = "As Colocado (mm2)"
        Hoja_Resultados.Cells(2, Col_Flexo + 1) = "Cuantía Colocada (%)"
        Hoja_Resultados.Cells(2, Col_Flexo + 2) = "As Requerido (mm2)"
        Hoja_Resultados.Cells(2, Col_Flexo + 3) = "Cuantía Requerida (%)"
        Hoja_Resultados.Cells(2, Col_Flexo + 4) = "Capacidad/Demanda"
        Rango(1, Col_Flexo, 1, Col_Flexo + N_Flexo - 1).Merge(True)

        Hoja_Resultados.Cells(1, Col_Cortante) = "Revisión Cortante"
        Hoja_Resultados.Cells(2, Col_Cortante) = "Av Req (mm2/m)"
        Hoja_Resultados.Cells(2, Col_Cortante + 1) = "Av Col (mm2/m)"
        Hoja_Resultados.Cells(2, Col_Cortante + 2) = "Av Col/Req"
        Rango(1, Col_Cortante, 1, Col_Cortante + N_Cortante - 1).Merge(True)

        Rango(1, Col_EB, 1, Col_Ultima).MergeCells = True
        Hoja_Resultados.Cells(1, Col_EB) = "Chequeo Elemento de Borde"
        Hoja_Resultados.Cells(2, Col_EB) = "Chequeo"
        Hoja_Resultados.Cells(2, Col_EB + 1) = "LH I Col (m)"
        Hoja_Resultados.Cells(2, Col_EB + 2) = "LH I Req (m)"
        Hoja_Resultados.Cells(2, Col_EB + 3) = "Chequeo LH I"
        Hoja_Resultados.Cells(2, Col_EB + 4) = "LH D Col (m)"
        Hoja_Resultados.Cells(2, Col_EB + 5) = "LH D Req (m)"
        Hoja_Resultados.Cells(2, Col_EB + 6) = "Chequeo LH D"

        Hoja_Resultados.Cells(2, Col_EB + 7) = "Tipo EB-Req I"
        Hoja_Resultados.Cells(2, Col_EB + 8) = "Tipo EB-Col I"
        Hoja_Resultados.Cells(2, Col_EB + 9) = "AshReq I (mm2)"
        Hoja_Resultados.Cells(2, Col_EB + 10) = "AshCol I (mm2)"
        Hoja_Resultados.Cells(2, Col_EB + 11) = "Chequeo EB I"

        Hoja_Resultados.Cells(2, Col_EB + 12) = "Tipo EB-Req D"
        Hoja_Resultados.Cells(2, Col_EB + 13) = "Tipo EB-Col D"
        Hoja_Resultados.Cells(2, Col_EB + 14) = "AshReq D (mm2)"
        Hoja_Resultados.Cells(2, Col_EB + 15) = "AshCol D (mm2)"
        Hoja_Resultados.Cells(2, Col_EB + 16) = "Chequeo EB D"

        Dim g As Integer = 3

        ' Solo muros con refuerzo guardado: uno sin calcular saldría entero en
        ' rojo (colocado = 0) y no se distinguiría de uno que no cumple.
        For Each Muro In murosCalculados

            For j = 0 To Muro.Lista_Secciones.Count - 1

                Dim Tramo = Muro.Lista_Secciones(j)

                ' Nombre del muro en TODAS las filas: así la tabla se puede
                ' filtrar y ordenar en Excel sin perder a qué muro pertenece.
                Hoja_Resultados.Cells(g, 1) = Muro.Name
                Hoja_Resultados.Cells(g, 2) = Muro.Label
                Hoja_Resultados.Cells(g, 3) = Tramo.Piso

                ' Extremo que gobierna y As con AgM (el área con que se calculó
                ' la cuantía colocada). Sin requerido -> F = NaN -> "-".
                Dim Flex = MurosResumenService.FlexionGobernante(Tramo)
                Hoja_Resultados.Cells(g, Col_Flexo) = Math.Round(Flex.AsCol, 2)
                Hoja_Resultados.Cells(g, Col_Flexo + 1) = Math.Round(Flex.CuantiaCol, 3)
                Hoja_Resultados.Cells(g, Col_Flexo + 2) = Math.Round(Flex.AsReq, 2)
                Hoja_Resultados.Cells(g, Col_Flexo + 3) = Math.Round(Flex.CuantiaReq, 3)
                EscribirFactor(Celda(g, Col_Flexo + 4), Flex.F)

                Hoja_Resultados.Cells(g, Col_Cortante) = Math.Round(Tramo.AsH_Req_Top, 2)
                Hoja_Resultados.Cells(g, Col_Cortante + 1) = Math.Round(Tramo.AsH_Col, 2)
                EscribirFactor(Celda(g, Col_Cortante + 2), MurosResumenService.RelacionCuantia(Tramo.AsH_Col, Tramo.AsH_Req_Top))

                If Tramo.Chequeo_EB_I_Top_Esf = "No requiere" And
                    Tramo.Chequeo_EB_D_Top_Esf = "No requiere" And
                    Tramo.Chequeo_EB_I_Bot_Esf = "No requiere" And
                    Tramo.Chequeo_EB_D_Bot_Esf = "No requiere" And
                    Tramo.Chequeo_EB_I_Top_Def = "No requiere" And
                    Tramo.Chequeo_EB_I_Bot_Def = "No requiere" And
                    Tramo.Chequeo_EB_D_Top_Def = "No requiere" And
                    Tramo.Chequeo_EB_D_Bot_Def = "No requiere" Then

                    Hoja_Resultados.Cells(g, Col_EB) = "No requiere"

                ElseIf (Tramo.Chequeo_EB_I_Bot_Esf = "Requiere" And Tramo.Chequeo_EB_I_Bot_Def = "Requiere") Or
                    (Tramo.Chequeo_EB_D_Bot_Esf = "Requiere" And Tramo.Chequeo_EB_D_Bot_Def = "Requiere") Then

                    Hoja_Resultados.Cells(g, Col_EB) = "Requiere por ambos"

                ElseIf (Tramo.Chequeo_EB_I_Bot_Esf = "Requiere" And Tramo.Chequeo_EB_I_Bot_Def = "No requiere") Or
                    (Tramo.Chequeo_EB_D_Bot_Esf = "Requiere" And Tramo.Chequeo_EB_D_Bot_Def = "No requiere") Then

                    Hoja_Resultados.Cells(g, Col_EB) = "Requiere por esfuerzos"

                ElseIf (Tramo.Chequeo_EB_I_Bot_Esf = "No requiere" And Tramo.Chequeo_EB_I_Bot_Def = "Requiere") Or
                    (Tramo.Chequeo_EB_D_Bot_Esf = "No requiere" And Tramo.Chequeo_EB_D_Bot_Def = "Requiere") Then

                    Hoja_Resultados.Cells(g, Col_EB) = "Requiere por deformaciones"
                End If

                Hoja_Resultados.Cells(g, Col_EB + 1) = Math.Round(Tramo.EB_I_Bot.L_EB, 2)
                Hoja_Resultados.Cells(g, Col_EB + 2) = Math.Round(Tramo.EB_I_Bot.L_EB_Req, 2)
                EscribirChequeo(Celda(g, Col_EB + 3), Tramo.EB_I_Bot.L_EB >= UMBRAL_CD * Tramo.EB_I_Bot.L_EB_Req)

                Hoja_Resultados.Cells(g, Col_EB + 4) = Math.Round(Tramo.EB_D_Bot.L_EB, 2)
                Hoja_Resultados.Cells(g, Col_EB + 5) = Math.Round(Tramo.EB_D_Bot.L_EB_Req, 2)
                EscribirChequeo(Celda(g, Col_EB + 6), Tramo.EB_D_Bot.L_EB >= UMBRAL_CD * Tramo.EB_D_Bot.L_EB_Req)

                Hoja_Resultados.Cells(g, Col_EB + 7) = Tramo.EB_I_Bot.Tipo_EB_Req
                Hoja_Resultados.Cells(g, Col_EB + 8) = Tramo.EB_I_Bot.Tipo_EB_Col
                Hoja_Resultados.Cells(g, Col_EB + 9) = Tramo.EB_I_Bot.RefH_Req
                Hoja_Resultados.Cells(g, Col_EB + 10) = Tramo.EB_I_Bot.RefH.Acero_T
                EscribirChequeo(Celda(g, Col_EB + 11), Tramo.EB_I_Bot.RefH_Req * UMBRAL_CD <= Tramo.EB_I_Bot.RefH.Acero_T)

                Hoja_Resultados.Cells(g, Col_EB + 12) = Tramo.EB_D_Bot.Tipo_EB_Req
                Hoja_Resultados.Cells(g, Col_EB + 13) = Tramo.EB_D_Bot.Tipo_EB_Col
                Hoja_Resultados.Cells(g, Col_EB + 14) = Tramo.EB_D_Bot.RefH_Req
                Hoja_Resultados.Cells(g, Col_EB + 15) = Tramo.EB_D_Bot.RefH.Acero_T
                EscribirChequeo(Celda(g, Col_EB + 16), Tramo.EB_D_Bot.RefH_Req * UMBRAL_CD <= Tramo.EB_D_Bot.RefH.Acero_T)

                g += 1
            Next
        Next

        ' Formato numérico de las columnas de acero y cuantía
        If g > 3 Then
            Rango(3, Col_Flexo, g - 1, Col_Flexo).NumberFormat = "0.00"
            Rango(3, Col_Flexo + 1, g - 1, Col_Flexo + 1).NumberFormat = "0.000"
            Rango(3, Col_Flexo + 2, g - 1, Col_Flexo + 2).NumberFormat = "0.00"
            Rango(3, Col_Flexo + 3, g - 1, Col_Flexo + 3).NumberFormat = "0.000"
            Rango(3, Col_Flexo + 4, g - 1, Col_Flexo + 4).NumberFormat = "0.00"
            Rango(3, Col_Cortante + 2, g - 1, Col_Cortante + 2).NumberFormat = "0.00"
        End If

        Dim saveFileDialog1 As New SaveFileDialog()
        saveFileDialog1.Title = "Guardar documento Excel"
        saveFileDialog1.Filter = "Excel File|*.xlsx"
        saveFileDialog1.FileName = Convert.ToString(Archivo & "_Proyecto - " & PagInfoGeneral.NameProject.Text)
        saveFileDialog1.ShowDialog()
        wbXL.SaveAs(saveFileDialog1.FileName)
        appXL.Workbooks.Close()
        appXL.Quit()

        If murosSinCalcular.Count > 0 Then
            Cursor = Cursors.Arrow
            MessageBox.Show(AvisoMurosSinCalcular(murosCalculados.Count, murosSinCalcular),
                            "Reporte Completo — muros sin calcular", MessageBoxButtons.OK, MessageBoxIcon.Information)
        End If

        System.Diagnostics.Process.Start(saveFileDialog1.FileName)
        Catch ex As Exception
            Logger.Error(ex, "Form_06_01_ResultadosMuros", "Error al exportar a Excel")
            MessageBox.Show("Error al exportar los datos a excel.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            ExcelExportService.CerrarYLiberar(appXL, wbXL, Hoja_Resultados)
            conexion.Close()
            Cursor = Cursors.Arrow
        End Try


    End Sub

    Private Sub Form_06_01_ResultadosMuros_Load(sender As Object, e As EventArgs) Handles MyBase.Load

        Dim nuevaFuente As Font = New Font("Microsoft Sans Serif", 10, FontStyle.Bold)

        ' Botón "Auditar EB..." en la barra: abre vista por piso × combinación
        ' con c, Lh y la fila gobernante resaltada.
        Dim itemAuditarEB As New ToolStripMenuItem("Auditar EB...")
        itemAuditarEB.ForeColor = Color.White
        itemAuditarEB.BackColor = Color.FromArgb(87, 87, 87)
        itemAuditarEB.ToolTipText = "Resumen por muro × piso × combinación del cálculo de c, Lh y LV"
        AddHandler itemAuditarEB.Click, Sub(s, ev)
                                            Using dlg As New Form_Muros_AuditoriaEB()
                                                dlg.MuroPreseleccionado = Combo_Elementos.Text
                                                dlg.ShowDialog(Me)
                                            End Using
                                        End Sub
        MenuStrip1.Items.Add(itemAuditarEB)

        AsegurarColumnasFlexo()

        Dim Tabla = Tabla_Result_Flexo
        For i = 0 To Tabla.ColumnCount - 1
            If Tabla.Columns(i).GetType() Is GetType(DataGridViewTextBoxColumn) Then
                Tabla.Columns(i).ReadOnly = True
                Tabla.Columns(i).SortMode = DataGridViewColumnSortMode.NotSortable
                Tabla.Columns(i).HeaderCell.Style.Font = nuevaFuente
            End If
        Next

        Tabla = Tabla_Result_Cortante
        For i = 0 To Tabla.ColumnCount - 1
            If Tabla.Columns(i).GetType() Is GetType(DataGridViewTextBoxColumn) Then
                Tabla.Columns(i).ReadOnly = True
                Tabla.Columns(i).SortMode = DataGridViewColumnSortMode.NotSortable
                Tabla.Columns(i).HeaderCell.Style.Font = nuevaFuente
            End If
        Next

        Tabla = Tabla_Result_EB1
        For i = 0 To Tabla.ColumnCount - 1
            If Tabla.Columns(i).GetType() Is GetType(DataGridViewTextBoxColumn) Then
                Tabla.Columns(i).ReadOnly = True
                Tabla.Columns(i).SortMode = DataGridViewColumnSortMode.NotSortable
                Tabla.Columns(i).HeaderCell.Style.Font = nuevaFuente
            End If
        Next

        Tabla = Tabla_Result_EB2
        For i = 0 To Tabla.ColumnCount - 1
            If Tabla.Columns(i).GetType() Is GetType(DataGridViewTextBoxColumn) Then
                Tabla.Columns(i).ReadOnly = True
                Tabla.Columns(i).SortMode = DataGridViewColumnSortMode.NotSortable
                Tabla.Columns(i).HeaderCell.Style.Font = nuevaFuente
            End If
        Next

        ' ── Tabs "Resumen" (por muro) y "Piso a Piso" (por sección) ─────────
        '    + filtro "Solo no cumplen" + accesos Dashboard/Planta.
        '    Las 4 tabs del Designer (Flexo, Cortante, EB1, EB2) quedan después
        '    del índice 1 y siguen activas con el muro del combo.
        ConstruirTabResumen(nuevaFuente)
        ConstruirTabPisoAPiso(nuevaFuente)
        ConstruirFiltroNoCumplen()
        AgregarAtajosMenu()
        PoblarTabResumen()
        PoblarTabPisoAPiso()

    End Sub

    ' Tooltip de las celdas de σ: muestra σ ETABS y σ ARCO (con su combinación
    ' gobernante) y cuál de los dos está en la tabla y decide el chequeo
    ' (MuroCService.SigmaChequeo). ARCO "calculó" si dejó combinación.
    Private Function TooltipSigma(etiqueta As String, sigmaEtabs As Single,
                                   sigmaArco As Single, comboArco As String) As String
        Dim usarARCO As Boolean = (proyecto.Elementos.Muros.Opt_Fuente_C_Chequeo = cMuros.eFuenteC.ARCO)
        Dim arcoCalculo = Not String.IsNullOrEmpty(comboArco)
        Dim sb As New System.Text.StringBuilder()
        sb.AppendLine($"Posición: {etiqueta}")
        If arcoCalculo Then
            sb.AppendLine($"σ ARCO:  {sigmaArco:0.00} MPa   (todas las combinaciones de diseño)")
            sb.AppendLine($"   combinación gobernante: {comboArco}")
        Else
            sb.AppendLine("σ ARCO:  sin cálculo (falta refuerzo o combinaciones de diseño)")
        End If
        sb.AppendLine($"σ ETABS: {sigmaEtabs:0.00} MPa   (Pier Design Summary)")
        If arcoCalculo AndAlso sigmaEtabs > 0 Then
            Dim dif As Single = (sigmaArco - sigmaEtabs) / sigmaEtabs * 100.0F
            sb.AppendLine($"Diferencia ARCO vs ETABS: {dif:+0.0;-0.0} %")
        End If
        sb.AppendLine()
        Dim usado = If(usarARCO AndAlso arcoCalculo, "σ ARCO", "σ ETABS")
        sb.AppendLine($"En la tabla y en el chequeo: {usado}")
        Return sb.ToString()
    End Function

    ' Tooltip comparativo para las celdas de c. Muestra el valor de la fuente
    ' no elegida (ARCO si se usa ETABS y viceversa) junto con la combinación
    ' gobernante del cálculo interno.
    Private Function TooltipC(etiqueta As String, cEtabs As Single, cArco As Single,
                               comboArco As String, usandoARCO As Boolean) As String
        Dim sb As New System.Text.StringBuilder()
        sb.AppendLine($"Posición: {etiqueta}")
        sb.AppendLine($"c ETABS: {cEtabs:0.0000} m")
        If cArco > 0 Then
            sb.AppendLine($"c ARCO:  {cArco:0.0000} m")
            If Not String.IsNullOrEmpty(comboArco) Then
                sb.AppendLine($"Combinación gobernante (ARCO): {comboArco}")
            End If
            If cEtabs > 0 Then
                Dim dif As Single = (cArco - cEtabs) / cEtabs * 100.0F
                sb.AppendLine($"Diferencia: {dif:+0.0;-0.0} %")
            End If
        Else
            sb.AppendLine("c ARCO: (sin cálculo — faltan combinaciones de sismo en la dirección del muro, o refuerzo)")
        End If
        sb.AppendLine()
        sb.AppendLine($"Fuente usada para chequeo: {If(usandoARCO, "ARCO", "ETABS")}")
        sb.AppendLine("c ARCO: solo combinaciones de sismo en la dirección del muro (C.21.9.6.2).")
        Return sb.ToString()
    End Function

    ' ─────────────────────────────────────────────────────────────────────
    '  Tab "Resumen" — una fila por muro con el peor factor en altura.
    '  Reusa MurosResumenService.CalcularFila (misma convención que el
    '  dashboard y el Resumen Ejecutivo, así no se contradicen).
    ' ─────────────────────────────────────────────────────────────────────
    Private Sub ConstruirTabResumen(fuenteHeader As Font)
        Dim tabResumen As New TabPage("Resumen") With {.BackColor = Color.White}
        _gridResumen = New DataGridView() With {
            .Name = "Tabla_Resumen",
            .Dock = DockStyle.Fill,
            .BackgroundColor = Color.Gainsboro,
            .BorderStyle = BorderStyle.Fixed3D,
            .AllowUserToAddRows = False,
            .AllowUserToResizeRows = False,
            .AllowUserToOrderColumns = False,
            .RowHeadersVisible = False,
            .SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            .MultiSelect = False,
            .ReadOnly = True,
            .ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize
        }
        _gridResumen.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
        _gridResumen.ColumnHeadersDefaultCellStyle.Font = fuenteHeader
        _gridResumen.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter

        Dim addCol = Sub(nombre As String, ancho As Integer)
                         Dim c As New DataGridViewTextBoxColumn() With {
                             .HeaderText = nombre,
                             .Width = ancho,
                             .SortMode = DataGridViewColumnSortMode.Automatic
                         }
                         _gridResumen.Columns.Add(c)
                     End Sub

        addCol("Muro", 120)
        addCol("Dir", 50)
        addCol("Lw (m)", 80)
        addCol("Hw (m)", 80)
        addCol("C/D Flexo", 100)
        addCol("Piso Flex", 90)
        addCol("C/D Cort", 100)
        addCol("Piso Cort", 90)
        addCol("EB Izq", 120)
        addCol("EB Der", 120)
        addCol("ALR G", 80)
        addCol("ALR D", 80)
        addCol("Estado", 110)

        AddHandler _gridResumen.CellDoubleClick, AddressOf TablaResumen_CellDoubleClick
        tabResumen.Controls.Add(_gridResumen)
        TabControl1.TabPages.Insert(0, tabResumen)
        TabControl1.SelectedIndex = 0
    End Sub

    Private Sub PoblarTabResumen()
        If _gridResumen Is Nothing Then Return
        _gridResumen.Rows.Clear()
        For Each m In proyecto.Elementos.Muros.Lista_Muros
            If m Is Nothing Then Continue For
            Dim fila = MurosResumenService.CalcularFila(m)
            Dim r As Integer = _gridResumen.Rows.Add()
            Dim row = _gridResumen.Rows(r)
            row.Cells(0).Value = fila.Label
            row.Cells(1).Value = fila.Direccion
            row.Cells(2).Value = Math.Round(fila.Lw, 2)
            row.Cells(3).Value = Math.Round(fila.Hw, 2)

            If fila.FFlexMin >= 0 Then
                row.Cells(4).Value = Math.Round(fila.FFlexMin, 2)
                PintarCeldaCD(row.Cells(4), fila.FFlexMin)
            Else
                row.Cells(4).Value = "—"
            End If
            row.Cells(5).Value = fila.PisoCriticoFlex

            If fila.FCortMin >= 0 Then
                row.Cells(6).Value = Math.Round(fila.FCortMin, 2)
                PintarCeldaCD(row.Cells(6), fila.FCortMin)
            Else
                row.Cells(6).Value = "—"
            End If
            row.Cells(7).Value = fila.PisoCriticoCort

            row.Cells(8).Value = fila.EBIzq
            PintarCeldaEB(row.Cells(8), fila.EBIzq)
            row.Cells(9).Value = fila.EBDer
            PintarCeldaEB(row.Cells(9), fila.EBDer)

            row.Cells(10).Value = Math.Round(fila.ALR_G, 3)
            row.Cells(11).Value = Math.Round(fila.ALR_D, 3)

            row.Cells(12).Value = If(fila.Cumple, "Cumple", "Revisar")
            FuncionColorCumple(_gridResumen, r, 12, If(fila.Cumple, "Cumple", "No cumple"))
            row.Tag = fila.Cumple
        Next
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  Tab "Piso a Piso" — una fila por sección (TODOS los muros × TODOS
    '  los pisos). Mantiene las tabs de detalle intactas: aquí se ve todo
    '  el inventario filtrable/ordenable sin cambiar de muro en el combo.
    ' ─────────────────────────────────────────────────────────────────────
    Private Sub ConstruirTabPisoAPiso(fuenteHeader As Font)
        Dim tabP As New TabPage("Piso a Piso") With {.BackColor = Color.White}
        _gridPisoAPiso = New DataGridView() With {
            .Name = "Tabla_PisoAPiso",
            .Dock = DockStyle.Fill,
            .BackgroundColor = Color.Gainsboro,
            .BorderStyle = BorderStyle.Fixed3D,
            .AllowUserToAddRows = False,
            .AllowUserToResizeRows = False,
            .AllowUserToOrderColumns = False,
            .RowHeadersVisible = False,
            .SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            .MultiSelect = False,
            .ReadOnly = True,
            .ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize
        }
        _gridPisoAPiso.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
        _gridPisoAPiso.ColumnHeadersDefaultCellStyle.Font = fuenteHeader
        _gridPisoAPiso.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter

        Dim addCol = Sub(nombre As String, ancho As Integer)
                         Dim c As New DataGridViewTextBoxColumn() With {
                             .HeaderText = nombre,
                             .Width = ancho,
                             .SortMode = DataGridViewColumnSortMode.Automatic
                         }
                         _gridPisoAPiso.Columns.Add(c)
                     End Sub

        addCol("Muro", 110)
        addCol("Piso", 80)
        addCol("Dir", 50)
        addCol("tw (m)", 70)
        addCol("Lw (m)", 70)
        ' Flexo-compresión del extremo que gobierna: las dos lecturas + definitivo.
        addCol("Ext.", 55)
        addCol("ρreq (%)", 75)
        addCol("ρcol (%)", 75)
        addCol("ρcol/ρreq", 80)
        addCol("C/D Diagrama", 95)
        addCol("C/D Flexo (def.)", 110)
        addCol("C/D Cort", 90)
        addCol("EB Izq", 115)
        addCol("EB Der", 115)
        addCol("Estado", 100)

        AddHandler _gridPisoAPiso.CellDoubleClick, AddressOf TablaPisoAPiso_CellDoubleClick
        tabP.Controls.Add(_gridPisoAPiso)
        ' Insertar en posición 1 — queda inmediatamente después del Resumen
        ' y antes de las tabs de detalle (Flexo, Cortante, EB1, EB2).
        TabControl1.TabPages.Insert(1, tabP)
    End Sub

    Private Sub PoblarTabPisoAPiso()
        If _gridPisoAPiso Is Nothing Then Return
        _gridPisoAPiso.Rows.Clear()
        For Each m In proyecto.Elementos.Muros.Lista_Muros
            If m Is Nothing OrElse m.Lista_Secciones Is Nothing Then Continue For
            For Each sec In m.Lista_Secciones
                If sec Is Nothing Then Continue For
                Dim fila = MurosResumenService.CalcularFilaSeccion(m, sec)
                Dim r As Integer = _gridPisoAPiso.Rows.Add()
                Dim row = _gridPisoAPiso.Rows(r)

                row.Cells(0).Value = fila.Muro
                row.Cells(1).Value = fila.Piso
                row.Cells(2).Value = m.Direccion.ToString()
                row.Cells(3).Value = Math.Round(fila.tw, 2)
                row.Cells(4).Value = Math.Round(fila.Lw, 2)

                ' Extremo que gobierna = el de menor factor definitivo con dato.
                Dim fT = MurosResumenService.FlexoExtremo(sec, True)
                Dim fB = MurosResumenService.FlexoExtremo(sec, False)
                Dim usarBot = Not Double.IsNaN(fB.FDef) AndAlso (Double.IsNaN(fT.FDef) OrElse fB.FDef < fT.FDef)
                Dim fx = If(usarBot, fB, fT)
                row.Cells(5).Value = If(usarBot, "Bot", "Top")
                row.Cells(6).Value = Math.Round(If(usarBot, sec.Cuantia_Bot_Req, sec.Cuantia_Top_Req), 3)
                row.Cells(7).Value = Math.Round(If(usarBot, sec.Cuantia_Bot_Col, sec.Cuantia_Top_Col), 3)
                row.Cells(8).Value = TextoFactor(fx.FCuantia)
                row.Cells(9).Value = TextoFactor(fx.FDI)
                row.Cells(10).Value = TextoFactor(fx.FDef)
                PintarFactor(row.Cells(8), fx.FCuantia)
                PintarFactor(row.Cells(9), fx.FDI)
                PintarFactor(row.Cells(10), fx.FDef)
                row.Cells(10).ToolTipText = TooltipFlexoCelda(sec, Not usarBot)

                If fila.FCortante > 0 Then
                    row.Cells(11).Value = Math.Round(fila.FCortante, 2)
                    PintarCeldaCD(row.Cells(11), fila.FCortante)
                Else
                    row.Cells(11).Value = "—"
                End If

                Dim txtEBI = PeorEBSeccion(fila.EB_I_Esf, fila.EB_I_Def)
                Dim txtEBD = PeorEBSeccion(fila.EB_D_Esf, fila.EB_D_Def)
                row.Cells(12).Value = txtEBI
                PintarCeldaEB(row.Cells(12), txtEBI)
                row.Cells(13).Value = txtEBD
                PintarCeldaEB(row.Cells(13), txtEBD)

                Dim estado = fila.EstadoGlobal
                row.Cells(14).Value = estado
                Select Case estado
                    Case "OK"
                        FuncionColorCumple(_gridPisoAPiso, r, 14, "Cumple")
                    Case "Sin dato"
                        row.Cells(14).Style.BackColor = Color.FromArgb(230, 230, 230)
                        row.Cells(14).Style.ForeColor = Color.FromArgb(90, 90, 90)
                    Case Else
                        FuncionColorCumple(_gridPisoAPiso, r, 14, "No cumple")
                End Select
                row.Tag = (estado = "OK")
            Next
        Next
    End Sub

    Private Sub TablaPisoAPiso_CellDoubleClick(sender As Object, e As DataGridViewCellEventArgs)
        If e.RowIndex < 0 Then Return
        Dim label = Convert.ToString(_gridPisoAPiso.Rows(e.RowIndex).Cells(0).Value)
        If String.IsNullOrEmpty(label) Then Return
        Dim m = proyecto.Elementos.Muros.Lista_Muros.FirstOrDefault(
            Function(x) x IsNot Nothing AndAlso x.Label = label)
        If m Is Nothing Then Return
        If Combo_Elementos.Items.Contains(m.Name) Then
            Combo_Elementos.Text = m.Name
            ' Tab 2 = Flexo-Compresión (índices 0 = Resumen, 1 = Piso a Piso)
            If TabControl1.TabPages.Count > 2 Then TabControl1.SelectedIndex = 2
        End If
    End Sub

    ' "Requiere" si alguno de los dos criterios lo requiere; "No requiere" si
    ' ambos están definidos y no lo requieren; "—" si no hay dato.
    Private Shared Function PeorEBSeccion(esf As String, def As String) As String
        If esf = "Requiere" OrElse def = "Requiere" Then Return "Requiere"
        If esf = "No requiere" OrElse def = "No requiere" Then Return "No Requiere"
        Return "—"
    End Function

    ' Tooltip para una celda del tab Flexo-Compresión — las DOS lecturas de
    ' cumplimiento (C/D del DI con el combo gobernante + relación de aceros
    ' ρ_col/ρ_req, que es lo que muestra la grilla). Así el usuario ve ambos
    ' veredictos cuando pueden diferir en el margen.
    Private Shared Function TooltipFlexoCelda(sec As SeccionMuro, esTop As Boolean) As String
        Dim sb As New System.Text.StringBuilder()
        sb.AppendLine($"Piso {sec.Piso} — {If(esTop, "Top", "Bottom")}")
        sb.AppendLine()

        Dim fDI = If(esTop, sec.Factor_Demanda_Flexo_Top, sec.Factor_Demanda_Flexo_Bot)
        If fDI > 0 AndAlso fDI < 99 Then
            Dim v = If(fDI >= UMBRAL_CD, "cumple", "no cumple")
            sb.AppendLine($"C/D del diagrama de interacción: {fDI:F2}  ({v})")
            Dim comboGob = If(esTop, sec.Combinacion_Demanda_Flexo_Top, sec.Combinacion_Demanda_Flexo_Bot)
            If Not String.IsNullOrEmpty(comboGob) Then
                sb.AppendLine($"  combo gobernante:  {comboGob}")
            End If
        Else
            sb.AppendLine("C/D del diagrama de interacción:  sin cálculo")
        End If

        Dim rCol = If(esTop, sec.Cuantia_Top_Col, sec.Cuantia_Bot_Col)
        Dim rReq = If(esTop, sec.Cuantia_Top_Req, sec.Cuantia_Bot_Req)
        If rReq > 0 Then
            Dim rel = rCol / rReq
            Dim v = If(rel >= UMBRAL_CD, "cumple", "no cumple")
            sb.AppendLine($"Relación de aceros ρcol/ρreq:    {rel:F2}  ({v})")
            sb.AppendLine($"  ρ colocada:   {rCol:F3} %")
            sb.AppendLine($"  ρ requerida:  {rReq:F3} %")
        Else
            sb.AppendLine("Relación de aceros ρcol/ρreq:    sin dato (ρreq = 0)")
        End If

        Dim ff = MurosResumenService.FlexoExtremo(sec, esTop)
        sb.AppendLine()
        If Double.IsNaN(ff.FDef) Then
            sb.AppendLine("Factor definitivo:  sin dato")
        Else
            Dim origen = If(Not Double.IsNaN(ff.FDI) AndAlso ff.FDef = ff.FDI, "diagrama de interacción", "relación de cuantías")
            sb.AppendLine($"Factor definitivo:  {ff.FDef:F2}  ← {origen}")
        End If
        sb.AppendLine("Regla: ambos cumplen → el menor · uno cumple → ese · ninguno → el mayor")

        Return sb.ToString().TrimEnd()
    End Function

    ' Semáforo de un factor C/D con el valor que se imprime (2 decimales).
    ' Sin dato (NaN) se deja sin color: ni cumple ni falla.
    Private Shared Sub PintarFactor(c As DataGridViewCell, v As Double)
        If Double.IsNaN(v) OrElse Double.IsInfinity(v) Then Return
        PintarCeldaCD(c, Math.Round(v, 2))
    End Sub

    ' Factor con 2 decimales; "—" si no hay dato (NaN), nunca 0 ni Infinity.
    Private Shared Function TextoFactor(v As Double) As String
        If Double.IsNaN(v) OrElse Double.IsInfinity(v) Then Return "—"
        Return v.ToString("0.00")
    End Function

    Private Shared Sub PintarCeldaCD(c As DataGridViewCell, v As Double)
        Dim cumple = v >= UMBRAL_CD
        c.Style.BackColor = If(cumple, Color.FromArgb(198, 239, 206), Color.FromArgb(255, 199, 206))
        c.Style.ForeColor = If(cumple, Color.FromArgb(0, 97, 0), Color.FromArgb(156, 0, 6))
    End Sub

    Private Shared Sub PintarCeldaEB(c As DataGridViewCell, txt As String)
        Select Case txt
            Case "No Requiere"
                c.Style.BackColor = Color.FromArgb(198, 239, 206)
                c.Style.ForeColor = Color.FromArgb(0, 97, 0)
            Case "No Especial", "Especializado"
                c.Style.BackColor = Color.FromArgb(255, 235, 170)
                c.Style.ForeColor = Color.FromArgb(120, 70, 0)
        End Select
    End Sub

    Private Sub TablaResumen_CellDoubleClick(sender As Object, e As DataGridViewCellEventArgs)
        If e.RowIndex < 0 Then Return
        Dim label = Convert.ToString(_gridResumen.Rows(e.RowIndex).Cells(0).Value)
        If String.IsNullOrEmpty(label) Then Return
        Dim m = proyecto.Elementos.Muros.Lista_Muros.FirstOrDefault(
            Function(x) x IsNot Nothing AndAlso x.Label = label)
        If m Is Nothing Then Return
        If Combo_Elementos.Items.Contains(m.Name) Then
            Combo_Elementos.Text = m.Name
            ' Tab 2 = Flexo-Compresión (índices 0 = Resumen, 1 = Piso a Piso)
            If TabControl1.TabPages.Count > 2 Then TabControl1.SelectedIndex = 2
        End If
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  Filtro "Solo elementos que no cumplen" — oculta filas en las tabs
    '  Resumen, Piso a Piso y en las 4 grillas detalle. El checkbox va en
    '  el MenuStrip vía ToolStripControlHost: en una versión anterior se
    '  anclaba a un Panel Dock=Top dentro de Panel1 y tapaba los headers
    '  del TabControl por el Z-order del docking.
    '
    '  Los índices de columnas de veredicto son los que pobló el Designer
    '  (Form_06_01_ResultadosMuros.Designer.vb) — si cambian ahí,
    '  actualizar también _colsChequeo.
    ' ─────────────────────────────────────────────────────────────────────
    Private Sub ConstruirFiltroNoCumplen()
        _chkNoCumplen = New CheckBox() With {
            .Text = "Solo no cumplen",
            .AutoSize = True,
            .BackColor = Color.FromArgb(87, 87, 87),
            .ForeColor = Color.White,
            .Font = New Font("Segoe UI", 9.5),
            .Padding = New Padding(10, 0, 0, 0)
        }
        AddHandler _chkNoCumplen.CheckedChanged, Sub(s, ev) AplicarFiltroNoCumplen()
        Dim host As New ToolStripControlHost(_chkNoCumplen) With {
            .BackColor = Color.FromArgb(87, 87, 87),
            .ForeColor = Color.White,
            .ToolTipText = "Oculta filas que cumplen en todas las tablas"
        }
        MenuStrip1.Items.Add(host)

        _colsChequeo = New Dictionary(Of DataGridView, Integer()) From {
            {Tabla_Result_Flexo, New Integer() {Column10.Index}},
            {Tabla_Result_Cortante, New Integer() {10, 14}},
            {Tabla_Result_EB1, New Integer() {14, 15, 18, 21, 23, 25}},
            {Tabla_Result_EB2, New Integer() {8, 14, 18, 22}}
        }
    End Sub

    Private Sub AplicarFiltroNoCumplen()
        If _chkNoCumplen Is Nothing Then Return
        Dim soloNo = _chkNoCumplen.Checked

        ' Tabs Resumen y Piso a Piso — row.Tag guarda True si cumple OK.
        For Each g In {_gridResumen, _gridPisoAPiso}
            If g Is Nothing Then Continue For
            For Each row As DataGridViewRow In g.Rows
                Dim cumple = (row.Tag IsNot Nothing AndAlso CBool(row.Tag))
                row.Visible = Not (soloNo AndAlso cumple)
            Next
        Next

        If _colsChequeo Is Nothing Then Return
        For Each kv In _colsChequeo
            Dim grid = kv.Key
            Dim cols = kv.Value
            For Each row As DataGridViewRow In grid.Rows
                Dim algoFalla = False
                For Each c In cols
                    If c >= row.Cells.Count Then Continue For
                    Dim v = Convert.ToString(row.Cells(c).Value)
                    If String.IsNullOrEmpty(v) Then Continue For
                    If v = "No cumple" OrElse v = "Revisar" OrElse v.StartsWith("Requiere") Then
                        algoFalla = True
                        Exit For
                    End If
                Next
                row.Visible = Not (soloNo AndAlso Not algoFalla)
            Next
        Next
    End Sub

    ' ─────────────────────────────────────────────────────────────────────
    '  Atajos en la barra: Dashboard (gráficas) y Planta de Muros.
    '  Se agregan dinámicamente como "Auditar EB" para no tocar Designer.
    ' ─────────────────────────────────────────────────────────────────────
    Private Sub AgregarAtajosMenu()
        Dim itemDashboard As New ToolStripMenuItem("Dashboard...")
        itemDashboard.ForeColor = Color.White
        itemDashboard.BackColor = Color.FromArgb(87, 87, 87)
        itemDashboard.ToolTipText = "Gráficas de C/D, ALR y categorías para todos los muros"
        AddHandler itemDashboard.Click, Sub(s, ev)
                                            Dim f As New Form_Graficos_Muros()
                                            f.Show(Me)
                                        End Sub
        MenuStrip1.Items.Add(itemDashboard)

        Dim itemPlanta As New ToolStripMenuItem("Planta de Muros...")
        itemPlanta.ForeColor = Color.White
        itemPlanta.BackColor = Color.FromArgb(87, 87, 87)
        itemPlanta.ToolTipText = "Vista en planta por piso con los muros coloreados por C/D"
        AddHandler itemPlanta.Click, AddressOf AbrirPlantaMuros
        MenuStrip1.Items.Add(itemPlanta)
    End Sub

    Private Sub AbrirPlantaMuros(sender As Object, e As EventArgs)
        If proyecto Is Nothing OrElse proyecto.Elementos.Muros Is Nothing OrElse
           proyecto.Elementos.Muros.Lista_Muros Is Nothing OrElse
           proyecto.Elementos.Muros.Lista_Muros.Count = 0 Then
            MessageBox.Show("No hay muros cargados.", "Sin datos",
                            MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        Dim form As New Form_Planta_Muros() With {
            .Proyecto = proyecto,
            .GridLines = proyecto?.Elementos?.Grids?.GridLines
        }
        Dim muro = proyecto.Elementos.Muros.Lista_Muros.FirstOrDefault(
            Function(m) m IsNot Nothing AndAlso m.Name = Combo_Elementos.Text)
        If muro IsNot Nothing Then form.Seleccionado = muro
        form.Show(Me)
    End Sub

End Class
