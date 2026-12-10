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

    ' Auditoría EB no modal: una sola ventana, que sigue al muro elegido en Combo_Elementos.
    Private _auditoriaEB As Form_Muros_AuditoriaEB

    Private Sub AbrirAuditoriaEB()
        If _auditoriaEB IsNot Nothing AndAlso Not _auditoriaEB.IsDisposed Then
            _auditoriaEB.MostrarMuro(Combo_Elementos.Text)
            If _auditoriaEB.WindowState = FormWindowState.Minimized Then _auditoriaEB.WindowState = FormWindowState.Normal
            _auditoriaEB.Activate()
            Return
        End If
        _auditoriaEB = New Form_Muros_AuditoriaEB() With {.MuroPreseleccionado = Combo_Elementos.Text}
        AddHandler _auditoriaEB.FormClosed, Sub() _auditoriaEB = Nothing
        _auditoriaEB.Show(Me)
    End Sub

    Private Sub Combo_Elementos_SelectedIndexChanged(sender As Object, e As EventArgs) Handles Combo_Elementos.SelectedIndexChanged
        If _auditoriaEB IsNot Nothing AndAlso Not _auditoriaEB.IsDisposed Then _auditoriaEB.MostrarMuro(Combo_Elementos.Text)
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
        ExportarExcel("Resumen de resultados", Function(muros) MurosResultadosExcelService.ResumenPorMuro(muros))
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
        ExportarExcel("Reporte completo", Function(muros) MurosResultadosExcelService.CompletoPorSeccion(muros))
    End Sub

    ''' <summary>
    ''' Exporta con ClosedXML (MurosResultadosExcelService). Solo muros con refuerzo guardado;
    ''' los demás se listan en un aviso. Cancelar el diálogo no hace nada.
    ''' </summary>
    Private Sub ExportarExcel(titulo As String, armar As Func(Of IEnumerable(Of Muro), ClosedXML.Excel.XLWorkbook))
        Dim lista = proyecto?.Elementos?.Muros?.Lista_Muros
        Dim calculados = MurosResumenService.MurosCalculados(If(lista, New List(Of Muro)))
        If calculados.Count = 0 Then
            MessageBox.Show("No hay muros calculados para exportar." & vbCrLf & "Asigne refuerzo a los muros en Info Muros.",
                            titulo, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        Dim sinCalcular = lista.Where(Function(m) m IsNot Nothing AndAlso Not calculados.Contains(m)).ToList()

        Dim ruta As String
        Using dlg As New SaveFileDialog With {
            .Title = "Guardar documento Excel", .Filter = "Excel|*.xlsx",
            .FileName = "RevisiónMuros_Proyecto - " & PagInfoGeneral.NameProject.Text}
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            ruta = dlg.FileName
        End Using

        Try
            Cursor = Cursors.WaitCursor
            Using wb = armar(lista)
                wb.SaveAs(ruta)
            End Using
            Cursor = Cursors.Arrow
            If sinCalcular.Count > 0 Then
                MessageBox.Show(AvisoMurosSinCalcular(calculados.Count, sinCalcular),
                                titulo & " — muros sin calcular", MessageBoxButtons.OK, MessageBoxIcon.Information)
            End If
            Process.Start(ruta)
        Catch ex As IO.IOException
            Cursor = Cursors.Arrow
            Logger.Error(ex, "Form_06_01_ResultadosMuros.ExportarExcel", ruta)
            MessageBox.Show("No se pudo guardar el archivo. ¿Está abierto en Excel?" & vbCrLf & ex.Message, titulo, MessageBoxButtons.OK, MessageBoxIcon.Warning)
        Catch ex As Exception
            Cursor = Cursors.Arrow
            Logger.Error(ex, "Form_06_01_ResultadosMuros.ExportarExcel", ruta)
            MessageBox.Show("Error al exportar los datos a Excel: " & ex.Message, titulo, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    Private Sub Form_06_01_ResultadosMuros_Load(sender As Object, e As EventArgs) Handles MyBase.Load

        Dim nuevaFuente As Font = New Font("Microsoft Sans Serif", 10, FontStyle.Bold)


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
        OrganizarMenu()
        ConstruirFiltroNoCumplen()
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
            .ToolTipText = "Oculta filas que cumplen en todas las tablas",
            .Alignment = ToolStripItemAlignment.Right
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
    '  Barra de menú, ordenada por intención:
    '    Ver          → vistas de los resultados (planta, dashboard, auditoría de EB)
    '    Reportes     → Excel y documentos (resumen, completo, ejecutivo, por muro, estado)
    '    Herramientas → laboratorio de EB (experimental)
    '    [Solo no cumplen] a la derecha: filtra todas las tablas.
    '  Se arma en código (como antes los atajos) para no tocar el Designer; los dos
    '  ítems de Excel del Designer se conservan con sus Handles.
    ' ─────────────────────────────────────────────────────────────────────
    Private Shared ReadOnly GrisMenu As Color = Color.FromArgb(87, 87, 87)

    Private Shared Function ItemMenu(texto As String, tip As String, accion As EventHandler) As ToolStripMenuItem
        Dim it As New ToolStripMenuItem(texto) With {.ForeColor = Color.White, .BackColor = GrisMenu, .ToolTipText = tip}
        If accion IsNot Nothing Then AddHandler it.Click, accion
        Return it
    End Function

    Private Shared Function Separador() As ToolStripSeparator
        Return New ToolStripSeparator With {.BackColor = GrisMenu, .ForeColor = Color.FromArgb(140, 140, 140)}
    End Function

    Private Function HayMuros() As Boolean
        Dim p = Form_00_PaginaPrincipal.proyecto
        If p IsNot Nothing AndAlso p.Elementos?.Muros?.Lista_Muros IsNot Nothing AndAlso p.Elementos.Muros.Lista_Muros.Count > 0 Then Return True
        MessageBox.Show("No hay muros cargados.", "Sin datos", MessageBoxButtons.OK, MessageBoxIcon.Information)
        Return False
    End Function

    Private Sub OrganizarMenu()
        MenuStrip1.Items.Clear()

        ' ── Ver ──
        Dim ver = ItemMenu("Ver", Nothing, Nothing)
        ver.DropDownItems.Add(ItemMenu("Planta de muros…", "Planta por piso con los muros coloreados por C/D y el alzado del muro elegido", AddressOf AbrirPlantaMuros))
        ver.DropDownItems.Add(ItemMenu("Muros protagónicos…", "Elegir en planta los muros protagónicos y ajustar el criterio de selección",
                                       Sub(s, ev) Form_Muros_Protagonicos.Abrir(Me, Form_00_PaginaPrincipal.proyecto)))
        ver.DropDownItems.Add(ItemMenu("Dashboard de gráficas…", "Ficha del edificio, mapa ALR–cortante y gráficas de C/D de todos los muros",
                                       Sub(s, ev)
                                           If HayMuros() Then Dim f As New Form_Graficos_Muros() : f.Show(Me)
                                       End Sub))
        ver.DropDownItems.Add(Separador())
        ver.DropDownItems.Add(ItemMenu("Auditoría de elementos de borde…", "Por muro × piso × combinación: c, Lh y LV con la fila gobernante resaltada",
                                       Sub(s, ev) AbrirAuditoriaEB()))

        ' ── Reportes ── (los dos de Excel vienen del Designer con su Handles)
        Dim rep = ExportarToolStripMenuItem
        rep.Text = "Reportes"
        rep.DropDownItems.Clear()
        ResultadosAExcelToolStripMenuItem1.Text = "Resumen de resultados (Excel)"
        ToolStripMenuItem1.Text = "Reporte completo por sección (Excel)"
        rep.DropDownItems.Add(ResultadosAExcelToolStripMenuItem1)
        rep.DropDownItems.Add(ToolStripMenuItem1)
        rep.DropDownItems.Add(Separador())
        rep.DropDownItems.Add(ItemMenu("Resumen por muro…", "Cuatro pestañas (flexo, cortante, EB, resumen) con exportación a Excel",
                                       Sub(s, ev)
                                           If HayMuros() Then
                                               Dim f As New Form_Reporte_Resumen_Muros() With {.Muros = Form_00_PaginaPrincipal.proyecto.Elementos.Muros.Lista_Muros}
                                               f.Show(Me)
                                           End If
                                       End Sub))
        rep.DropDownItems.Add(ItemMenu("Resumen ejecutivo…", "Una fila por muro con su veredicto; opción de ver solo los que tienen observaciones",
                                       Sub(s, ev)
                                           If HayMuros() Then
                                               Dim f As New Form_Reporte_Ejecutivo_Muros() With {.Muros = Form_00_PaginaPrincipal.proyecto.Elementos.Muros.Lista_Muros}
                                               f.Show(Me)
                                           End If
                                       End Sub))
        rep.DropDownItems.Add(ItemMenu("Reporte Inicial de Muros…", "Revisión conceptual del edificio de muros: densidad, derivas, ALR, protagónicos y recomendaciones",
                                       Sub(s, ev)
                                           If HayMuros() Then Form_InformeEstadoMuros.Mostrar(Form_00_PaginaPrincipal.proyecto)
                                       End Sub))

        ' ── Herramientas ──
        Dim herr = ItemMenu("Herramientas", Nothing, Nothing)
        Dim lab = ItemMenu("Laboratorio de elementos de borde (experimental)…",
                           "Estudio de métodos de EB por muro: NSR-10, altura restante, deriva, curvaturas y fibras. Solo lectura: no cambia el diseño",
                           Sub(s, ev) Form_LaboratorioEB.Abrir(Me, Form_00_PaginaPrincipal.proyecto, Combo_Elementos.Text))
        lab.ForeColor = Color.FromArgb(255, 213, 79)
        herr.DropDownItems.Add(lab)
        herr.DropDownItems.Add(ItemMenu("Exportar base de muros (análisis)…",
                                        "XLSX con una fila por extremo I/D en la sección de base; incluye c, c_lim, σ, combos gobernantes de c y σ, y ratios para correlación esfuerzos↔deformaciones",
                                        AddressOf ExportarBaseMuros_Click))

        For Each it In {ver, rep, herr}
            it.ForeColor = Color.White
            MenuStrip1.Items.Add(it)
        Next
    End Sub

    ''' <summary>Export para análisis externo: una fila por extremo I/D en la base.
    ''' No pasa por MurosResumenService.MurosCalculados porque el filtro ya vive en
    ''' MurosExportBaseService.Recopilar (chequea Ref_Modificado + combinaciones).</summary>
    Private Sub ExportarBaseMuros_Click(sender As Object, e As EventArgs)
        If proyecto?.Elementos?.Muros Is Nothing OrElse
           proyecto.Elementos.Muros.Lista_Muros Is Nothing OrElse
           proyecto.Elementos.Muros.Lista_Muros.Count = 0 Then
            MessageBox.Show("No hay muros cargados.", "Exportar base de muros",
                            MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If

        Dim ruta As String
        Using dlg As New SaveFileDialog With {
            .Title = "Exportar base de muros (análisis)",
            .Filter = "Excel|*.xlsx",
            .FileName = "BaseMuros_Analisis - " & PagInfoGeneral.NameProject.Text}
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            ruta = dlg.FileName
        End Using

        Try
            Cursor = Cursors.WaitCursor
            Dim n = MurosExportBaseService.ExportarAArchivo(proyecto, ruta)
            Cursor = Cursors.Arrow
            If n = 0 Then
                MessageBox.Show("Ningún muro tenía datos suficientes (refuerzo guardado + combinaciones) en la sección de base.",
                                "Exportar base de muros", MessageBoxButtons.OK, MessageBoxIcon.Information)
                Return
            End If
            Logger.Info("Form_06_01_ResultadosMuros.ExportarBaseMuros",
                        $"{n} filas escritas en {ruta}")
            Process.Start(ruta)
        Catch ex As IO.IOException
            Cursor = Cursors.Arrow
            Logger.Error(ex, "Form_06_01_ResultadosMuros.ExportarBaseMuros", ruta)
            MessageBox.Show("No se pudo guardar el archivo. ¿Está abierto en Excel?" & vbCrLf & ex.Message,
                            "Exportar base de muros", MessageBoxButtons.OK, MessageBoxIcon.Warning)
        Catch ex As Exception
            Cursor = Cursors.Arrow
            Logger.Error(ex, "Form_06_01_ResultadosMuros.ExportarBaseMuros", ruta)
            MessageBox.Show("Error al exportar: " & ex.Message, "Exportar base de muros",
                            MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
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
