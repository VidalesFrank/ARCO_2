Imports ClosedXML.Excel
Imports ARCO.eNumeradores

''' <summary>
''' Exporta una tabla "larga" (una fila por extremo I/D de la sección de base de cada muro)
''' para análisis estadístico externo (base de datos / regresión). La idea: poder correlacionar
''' esfuerzos vs deformaciones — cuándo un muro "pide" EB por C.21.9.6.2 (c ≥ c_lim) vs por
''' C.21.9.6.3 (σ ≥ 0.20·fc) — y ver si ambos criterios son redundantes o complementarios
''' para la tipología del proyecto.
'''
''' Decisión 2026-12-07 (confirmada por el ingeniero): dos tripletas P/M/V por fila — la del
''' combo que gobierna c (por deformaciones, filtrado por dirección del muro) y la del combo
''' que gobierna σ en el extremo (por esfuerzos, todas las combinaciones de diseño). Mezclar
''' "una envolvente para todo" no sirve para la regresión: pierde correlación σ ↔ combo.
'''
''' Sólo lectura: nunca muta refuerzo ni geometría. Reutiliza MuroCService.DetalleAuditoria
''' para no duplicar la lógica de c y σ ya validada en el resto del módulo.
''' </summary>
Public NotInheritable Class MurosExportBaseService

    Private Sub New()
    End Sub

    ''' <summary>Fila de la tabla. Una por (muro, extremo I/D) en la sección de base.
    ''' Unidades: longitudes en m, fuerzas en kN, momentos en kN·m, esfuerzos en MPa,
    ''' cuantías en %. Veredictos booleanos a partir de los ratios normativos.</summary>
    Public Class FilaExportBase
        ' ── Identificación ──
        Public Label As String
        Public Direccion As String        ' "X" / "Y"
        Public Extremo As String          ' "I" / "D"
        Public PisoBase As String
        Public ZBase As Single
        ' ── Geometría ──
        Public Lw As Single
        Public Tw As Single
        Public Hw As Single
        Public Hw_Lw As Single
        Public Ag As Single
        ' ── Material ──
        Public Fc As Single
        Public Fy As Single
        Public NDE As String
        ' ── Refuerzo colocado ──
        Public RhoVertAlma As Single      ' % — total del alma (incluye malla electrosoldada)
        Public AsVertAlma As Single       ' mm²
        Public RhoColEB As Single         ' % — longitudinal del EB en el extremo
        Public AsEB As Single             ' mm² — barras longitudinales del EB
        Public L_EB_Col As Single
        ' ── EB requerido ──
        Public L_EB_Req As Single
        Public LV_Req_Def As Single       ' por deformaciones (del muro)
        Public LV_Req_Esf As Single       ' por esfuerzos (del muro)
        Public LV_Criterio As String      ' "SumaPisos" o "Demanda" = máx(Lw, Mu/4Vu)
        Public TipoEBCol As String
        Public TipoEBReq As String
        ' ── Deformaciones (C.21.9.6.2) ──
        Public Du_Hw As Single            ' δu/hw efectivo usado por ARCO
        Public C_Lim As Single
        Public C As Single
        Public ComboC As String
        Public Pu_C As Single             ' con signo: compresión > 0, tracción < 0
        Public Mu_C As Single
        Public Vu_C As Single
        Public MuSobre4Vu_C As Single
        ' ── Esfuerzos (C.21.9.6.3) del extremo ──
        Public ComboSigma As String
        Public Pu_Sigma As Single
        Public Mu_Sigma As Single
        Public Vu_Sigma As Single
        Public SigmaMax As Single         ' σ_I ó σ_D según extremo, MPa
        Public Limite_020fc As Single     ' 0.20·fc (MPa)
        Public Limite_015fc As Single     ' 0.15·fc (MPa)
        ' ── Envolvente base (referencia) ──
        Public Pmax As Single
        Public Pmin As Single
        Public Vmax As Single
        Public Mmax As Single
        Public MuSobre4Vu_Env As Single
        ' ── Veredictos + ratios para regresión ──
        Public PideEBDef As Boolean
        Public PideEBEsf As Boolean
        Public SuspendeEB As Boolean
        Public CumpleFlexo As Boolean
        Public C_sobre_Clim As Single
        Public Sigma_sobre_020fc As Single
        Public Sigma_sobre_015fc As Single
    End Class

    ''' <summary>Recorre los muros calculados (<see cref="Muro.Ref_Modificado_Muros"/>),
    ''' toma la sección de base (menor <c>Coor_Z_Bot</c>) y emite dos filas por muro
    ''' (extremo I y extremo D). Si el muro no tiene combinaciones de diseño en la base
    ''' o no hay refuerzo para correr el diagrama, se omite en silencio (igual que los
    ''' otros exports de Resultados).</summary>
    Public Shared Function Recopilar(proyecto As Proyecto) As List(Of FilaExportBase)
        Dim filas As New List(Of FilaExportBase)()
        If proyecto Is Nothing Then Return filas
        Dim muros = proyecto.Elementos?.Muros
        If muros Is Nothing OrElse muros.Lista_Muros Is Nothing Then Return filas

        Dim porDemanda = muros.LvReportePorDemanda()
        Dim nde As String = If(proyecto.ParametrosSismicos Is Nothing, "",
                               proyecto.ParametrosSismicos.NDE.ToString())

        For Each m In muros.Lista_Muros
            If m Is Nothing OrElse Not m.Ref_Modificado_Muros Then Continue For
            Dim sec = SeccionBaseDe(m)
            If sec Is Nothing Then Continue For
            If sec.Lw_Planos <= 0 OrElse sec.tw_Planos <= 0 Then Continue For

            ' En la "sección de base" los chequeos físicos son del lado Bot (fondo de esa sección = base del muro).
            Dim refBot = MuroService.RefuerzoParaDI(sec, esTop:=False)
            Dim detalle = MuroCService.DetalleAuditoria(sec, muros, refBot, esTop:=False)
            If detalle Is Nothing OrElse detalle.Count = 0 Then Continue For

            Dim gobC = detalle.FirstOrDefault(Function(d) d.EsGobernanteC AndAlso d.EntraEnC)
            Dim gobSigmaI = detalle.OrderByDescending(Function(d) d.Sigma_I).FirstOrDefault()
            Dim gobSigmaD = detalle.OrderByDescending(Function(d) d.Sigma_D).FirstOrDefault()

            ' Envolvente base: sobre las combinaciones efectivamente evaluadas (todas las de diseño).
            Dim pMax = detalle.Max(Function(d) d.Pu)
            Dim pMin = detalle.Min(Function(d) d.Pu)
            Dim vMax = detalle.Max(Function(d) d.Vu)
            Dim mMax = detalle.Max(Function(d) d.Mu)
            Dim muSobre4VuEnv As Single = If(vMax > 0.001F, mMax / (4.0F * vMax), 0.0F)

            Dim fc = sec.fc
            Dim fy = If(sec.fy > 0, sec.fy, 420.0F)
            Dim ag = sec.Lw_Planos * sec.tw_Planos
            Dim hwLw = If(sec.Lw_Planos > 0, m.Hw / sec.Lw_Planos, 0.0F)
            ' δu/hw efectivo: el que ARCO usó en c_lim (ya con el piso 0.007/0.0035 aplicado).
            Dim duHw As Single = If(sec.C_Limite > 0, sec.Lw_Planos / (600.0F * sec.C_Limite), 0.0F)

            For Each esIzq In {True, False}
                Dim ext As String = If(esIzq, "I", "D")
                Dim eb As SeccionMuro.ElementoBorde = If(esIzq, sec.EB_I_Bot, sec.EB_D_Bot)
                Dim gobSigma = If(esIzq, gobSigmaI, gobSigmaD)
                Dim sigma As Single = 0
                If gobSigma IsNot Nothing Then
                    sigma = If(esIzq, gobSigma.Sigma_I, gobSigma.Sigma_D)
                End If

                Dim fila As New FilaExportBase() With {
                    .Label = m.Label,
                    .Direccion = sec.Direccion_Muro.ToString(),
                    .Extremo = ext,
                    .PisoBase = sec.Name,
                    .ZBase = sec.Coor_Z_Bot,
                    .Lw = sec.Lw_Planos,
                    .Tw = sec.tw_Planos,
                    .Hw = m.Hw,
                    .Hw_Lw = hwLw,
                    .Ag = ag,
                    .Fc = fc, .Fy = fy, .NDE = nde,
                    .RhoVertAlma = sec.Cuantia_Bot_Col,
                    .AsVertAlma = sec.AsT_Bot_Col,
                    .RhoColEB = If(eb Is Nothing, 0.0F, eb.Cuantia_L),
                    .AsEB = AreaRefuerzoEB(eb),
                    .L_EB_Col = If(eb Is Nothing, 0.0F, eb.L_EB),
                    .L_EB_Req = If(eb Is Nothing, 0.0F, eb.L_EB_Req),
                    .LV_Req_Def = MuroCService.LvReqDeformaciones(m, esIzq, porDemanda),
                    .LV_Req_Esf = MuroCService.LvReqEsfuerzos(m, esIzq, porDemanda),
                    .LV_Criterio = If(porDemanda, "Demanda", "SumaPisos"),
                    .TipoEBCol = If(eb Is Nothing, "", eb.Tipo_EB_Col),
                    .TipoEBReq = If(eb Is Nothing, "", eb.Tipo_EB_Req),
                    .Du_Hw = duHw,
                    .C_Lim = sec.C_Limite,
                    .C = If(gobC Is Nothing, 0.0F, gobC.c),
                    .ComboC = If(gobC Is Nothing, "", gobC.Combo),
                    .Pu_C = If(gobC Is Nothing, 0.0F, gobC.Pu),
                    .Mu_C = If(gobC Is Nothing, 0.0F, gobC.Mu),
                    .Vu_C = If(gobC Is Nothing, 0.0F, gobC.Vu),
                    .MuSobre4Vu_C = If(gobC Is Nothing, 0.0F, gobC.MuSobre4Vu),
                    .ComboSigma = If(gobSigma Is Nothing, "", gobSigma.Combo),
                    .Pu_Sigma = If(gobSigma Is Nothing, 0.0F, gobSigma.Pu),
                    .Mu_Sigma = If(gobSigma Is Nothing, 0.0F, gobSigma.Mu),
                    .Vu_Sigma = If(gobSigma Is Nothing, 0.0F, gobSigma.Vu),
                    .SigmaMax = sigma,
                    .Limite_020fc = 0.2F * fc,
                    .Limite_015fc = 0.15F * fc,
                    .Pmax = pMax, .Pmin = pMin, .Vmax = vMax, .Mmax = mMax,
                    .MuSobre4Vu_Env = muSobre4VuEnv,
                    .CumpleFlexo = (If(esIzq, sec.F_Flexo_Bot, sec.F_Flexo_Bot)) >= Funciones_00_Varias.UMBRAL_CD
                }
                fila.C_sobre_Clim = If(sec.C_Limite > 0 AndAlso gobC IsNot Nothing, gobC.c / sec.C_Limite, 0.0F)
                fila.Sigma_sobre_020fc = If(fc > 0, sigma / (0.2F * fc), 0.0F)
                fila.Sigma_sobre_015fc = If(fc > 0, sigma / (0.15F * fc), 0.0F)
                fila.PideEBDef = fila.C_sobre_Clim >= 1.0F
                fila.PideEBEsf = fila.Sigma_sobre_020fc >= 1.0F
                fila.SuspendeEB = fila.Sigma_sobre_015fc < 1.0F
                filas.Add(fila)
            Next
        Next
        Return filas
    End Function

    ''' <summary>Arma el libro XLSX con una sola hoja ("BaseMuros") en formato ancho.
    ''' El consumidor típico es pandas/SQL: valores numéricos crudos, sin formato de C/D
    ''' ni semáforos. Nombres de columna estables (snake-ish en PascalCase breve).</summary>
    Public Shared Function ConstruirXlsx(filas As IEnumerable(Of FilaExportBase)) As XLWorkbook
        Dim wb As New XLWorkbook()
        Dim ws = wb.Worksheets.Add("BaseMuros")

        Dim encabezados As String() = {
            "Label", "Direccion", "Extremo", "PisoBase", "ZBase_m",
            "Lw_m", "tw_m", "Hw_m", "Hw_Lw", "Ag_m2",
            "fc_MPa", "fy_MPa", "NDE",
            "RhoVertAlma_pct", "AsVertAlma_mm2", "RhoColEB_pct", "AsEB_mm2", "L_EB_Col_m",
            "L_EB_Req_m", "LV_Req_Def_m", "LV_Req_Esf_m", "TipoEB_Col", "TipoEB_Req",
            "DuHw", "C_Lim_m", "C_m", "Combo_C", "Pu_C_kN", "Mu_C_kNm", "Vu_C_kN", "MuSobre4Vu_C_m",
            "Combo_Sigma", "Pu_Sigma_kN", "Mu_Sigma_kNm", "Vu_Sigma_kN",
            "Sigma_MPa", "Limite_020fc_MPa", "Limite_015fc_MPa",
            "Pmax_kN", "Pmin_kN", "Vmax_kN", "Mmax_kNm", "MuSobre4Vu_Env_m",
            "PideEB_Def", "PideEB_Esf", "SuspendeEB_015fc", "CumpleFlexo",
            "Ratio_C_Clim", "Ratio_Sigma_020fc", "Ratio_Sigma_015fc",
            "LV_Criterio"
        }
        For i = 0 To encabezados.Length - 1
            ws.Cell(1, i + 1).Value = encabezados(i)
        Next
        ws.Range(1, 1, 1, encabezados.Length).Style.Font.Bold = True
        ws.Range(1, 1, 1, encabezados.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#595959")
        ws.Range(1, 1, 1, encabezados.Length).Style.Font.FontColor = XLColor.White
        ws.Range(1, 1, 1, encabezados.Length).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center
        ws.Row(1).Height = 22

        Dim fila As Integer = 2
        For Each f In filas
            Dim c As Integer = 1
            ws.Cell(fila, c).Value = If(f.Label, "") : c += 1
            ws.Cell(fila, c).Value = If(f.Direccion, "") : c += 1
            ws.Cell(fila, c).Value = If(f.Extremo, "") : c += 1
            ws.Cell(fila, c).Value = If(f.PisoBase, "") : c += 1
            ws.Cell(fila, c).Value = Safe(f.ZBase) : c += 1
            ws.Cell(fila, c).Value = Safe(f.Lw) : c += 1
            ws.Cell(fila, c).Value = Safe(f.Tw) : c += 1
            ws.Cell(fila, c).Value = Safe(f.Hw) : c += 1
            ws.Cell(fila, c).Value = Safe(f.Hw_Lw) : c += 1
            ws.Cell(fila, c).Value = Safe(f.Ag) : c += 1
            ws.Cell(fila, c).Value = Safe(f.Fc) : c += 1
            ws.Cell(fila, c).Value = Safe(f.Fy) : c += 1
            ws.Cell(fila, c).Value = If(f.NDE, "") : c += 1
            ws.Cell(fila, c).Value = Safe(f.RhoVertAlma) : c += 1
            ws.Cell(fila, c).Value = Safe(f.AsVertAlma) : c += 1
            ws.Cell(fila, c).Value = Safe(f.RhoColEB) : c += 1
            ws.Cell(fila, c).Value = Safe(f.AsEB) : c += 1
            ws.Cell(fila, c).Value = Safe(f.L_EB_Col) : c += 1
            ws.Cell(fila, c).Value = Safe(f.L_EB_Req) : c += 1
            ws.Cell(fila, c).Value = Safe(f.LV_Req_Def) : c += 1
            ws.Cell(fila, c).Value = Safe(f.LV_Req_Esf) : c += 1
            ws.Cell(fila, c).Value = If(f.TipoEBCol, "") : c += 1
            ws.Cell(fila, c).Value = If(f.TipoEBReq, "") : c += 1
            ws.Cell(fila, c).Value = Safe(f.Du_Hw) : c += 1
            ws.Cell(fila, c).Value = Safe(f.C_Lim) : c += 1
            ws.Cell(fila, c).Value = Safe(f.C) : c += 1
            ws.Cell(fila, c).Value = If(f.ComboC, "") : c += 1
            ws.Cell(fila, c).Value = Safe(f.Pu_C) : c += 1
            ws.Cell(fila, c).Value = Safe(f.Mu_C) : c += 1
            ws.Cell(fila, c).Value = Safe(f.Vu_C) : c += 1
            ws.Cell(fila, c).Value = Safe(f.MuSobre4Vu_C) : c += 1
            ws.Cell(fila, c).Value = If(f.ComboSigma, "") : c += 1
            ws.Cell(fila, c).Value = Safe(f.Pu_Sigma) : c += 1
            ws.Cell(fila, c).Value = Safe(f.Mu_Sigma) : c += 1
            ws.Cell(fila, c).Value = Safe(f.Vu_Sigma) : c += 1
            ws.Cell(fila, c).Value = Safe(f.SigmaMax) : c += 1
            ws.Cell(fila, c).Value = Safe(f.Limite_020fc) : c += 1
            ws.Cell(fila, c).Value = Safe(f.Limite_015fc) : c += 1
            ws.Cell(fila, c).Value = Safe(f.Pmax) : c += 1
            ws.Cell(fila, c).Value = Safe(f.Pmin) : c += 1
            ws.Cell(fila, c).Value = Safe(f.Vmax) : c += 1
            ws.Cell(fila, c).Value = Safe(f.Mmax) : c += 1
            ws.Cell(fila, c).Value = Safe(f.MuSobre4Vu_Env) : c += 1
            ws.Cell(fila, c).Value = f.PideEBDef : c += 1
            ws.Cell(fila, c).Value = f.PideEBEsf : c += 1
            ws.Cell(fila, c).Value = f.SuspendeEB : c += 1
            ws.Cell(fila, c).Value = f.CumpleFlexo : c += 1
            ws.Cell(fila, c).Value = Safe(f.C_sobre_Clim) : c += 1
            ws.Cell(fila, c).Value = Safe(f.Sigma_sobre_020fc) : c += 1
            ws.Cell(fila, c).Value = Safe(f.Sigma_sobre_015fc) : c += 1
            ws.Cell(fila, c).Value = If(f.LV_Criterio, "") : c += 1
            fila += 1
        Next

        If fila > 2 Then
            ws.Range(2, 1, fila - 1, encabezados.Length).Style.Border.InsideBorder = XLBorderStyleValues.Hair
            ws.Range(2, 1, fila - 1, encabezados.Length).Style.Border.OutsideBorder = XLBorderStyleValues.Thin
            ws.Range(1, 1, fila - 1, encabezados.Length).SetAutoFilter()
        End If
        ws.Columns(1, encabezados.Length).AdjustToContents()
        ws.SheetView.FreezeRows(1)
        ws.ShowGridLines = False
        Return wb
    End Function

    ''' <summary>Fachada: recopila + exporta a la ruta dada. Devuelve el número de filas escritas
    ''' (= 2 × muros calculados con combinaciones válidas en la base).</summary>
    Public Shared Function ExportarAArchivo(proyecto As Proyecto, ruta As String) As Integer
        Dim filas = Recopilar(proyecto)
        Using wb = ConstruirXlsx(filas)
            wb.SaveAs(ruta)
        End Using
        Return filas.Count
    End Function

    ' ─── Helpers privados ────────────────────────────────────────────────

    Private Shared Function SeccionBaseDe(m As Muro) As SeccionMuro
        If m?.Lista_Secciones Is Nothing Then Return Nothing
        Return m.Lista_Secciones.Where(Function(s) s IsNot Nothing).
                                 OrderBy(Function(s) s.Coor_Z_Bot).
                                 FirstOrDefault()
    End Function

    ''' <summary>Convierte un Single a Double saneado para ClosedXML: NaN/Infinity → 0.
    ''' El motor de c (<c>AnalisisSeccionV2Service.CalcularEjeNeutroDadoP</c>) puede devolver
    ''' NaN/Infinity en combinaciones degeneradas (Pu muy tracción, Mu ≈ 0), y los .esm
    ''' anteriores a 2026-11-28 pueden traer Hw/AxisAngle en NaN. ClosedXML lanza
    ''' <c>ArgumentException "Value can't be NaN or infinity"</c> si recibe cualquiera.</summary>
    Private Shared Function Safe(v As Single) As Double
        If Single.IsNaN(v) OrElse Single.IsInfinity(v) Then Return 0.0
        Return CDbl(v)
    End Function

    Private Shared Function AreaRefuerzoEB(eb As SeccionMuro.ElementoBorde) As Single
        If eb Is Nothing OrElse eb.Barras_L Is Nothing Then Return 0
        Dim total As Single = 0
        total += Funciones_00_Varias.AreaRefuerzo("#2") * eb.Barras_L.Barras_2
        total += Funciones_00_Varias.AreaRefuerzo("#3") * eb.Barras_L.Barras_3
        total += Funciones_00_Varias.AreaRefuerzo("#4") * eb.Barras_L.Barras_4
        total += Funciones_00_Varias.AreaRefuerzo("#5") * eb.Barras_L.Barras_5
        total += Funciones_00_Varias.AreaRefuerzo("#6") * eb.Barras_L.Barras_6
        total += Funciones_00_Varias.AreaRefuerzo("#7") * eb.Barras_L.Barras_7
        total += Funciones_00_Varias.AreaRefuerzo("#8") * eb.Barras_L.Barras_8
        total += Funciones_00_Varias.AreaRefuerzo("#10") * eb.Barras_L.Barras_10
        Return total
    End Function

End Class
