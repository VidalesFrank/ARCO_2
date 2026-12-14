Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports System.Linq
Imports ARCO

''' <summary>
''' Mejoras del módulo de Pilotes (2026-12-14):
'''   · momento residual y flexo-compresión por DADO (no en el tipo compartido)
'''   · veredicto único con los chequeos de pilotes y de dado
'''   · carga lateral en los pilotes (geotécnica y φVc)
''' </summary>
<TestClass>
Public Class PiloteVeredictoLateralTests

    Private Shared Function Contenedor() As cPilotes
        Dim c As New cPilotes()
        c.TiposPilote.Add(New TipoPilote With {
            .Nombre = "PP60", .Tipo = eTipoPilote.Perforado,
            .Diametro = 0.6, .Longitud = 15, .Qc_Admisible = 2000, .Qt_Admisible = 0,
            .Fc = 21, .Fy = 420, .NumBarras_Long = 6, .Diametro_Barra_Long = "#5"})
        Dim td As New TipoDado With {
            .Nombre = "D1", .Espesor = 0.8, .Fc = 21, .Fy = 420,
            .LadoColumna_X = 0.4, .LadoColumna_Y = 0.4, .Beta_Puntal = 0.75,
            .NumBarras_Inf_X = 10, .Diametro_Barras_Inf_X = "#6",
            .NumBarras_Inf_Y = 10, .Diametro_Barras_Inf_Y = "#6"}
        td.Pilotes.Add(New PilotePosicion(-0.9, -0.9, "PP60"))
        td.Pilotes.Add(New PilotePosicion(0.9, -0.9, "PP60"))
        td.Pilotes.Add(New PilotePosicion(-0.9, 0.9, "PP60"))
        td.Pilotes.Add(New PilotePosicion(0.9, 0.9, "PP60"))
        td.Poligono = PiloteService.GenerarPoligonoRectangular(2.6, 2.6)
        c.TiposDado.Add(td)
        Return c
    End Function

    Private Shared Function AgregarDado(c As cPilotes, label As String, fz As Double, mx As Double, my As Double,
                                        Optional vx As Double = 0, Optional vy As Double = 0) As Dado
        Dim d As New Dado With {.JointLabel = label, .NombreTipoDado = "D1"}
        d.Combinaciones.Add(New CombinacionDado With {.LoadCase = "U1", .FZ = fz, .MX = mx, .MY = my, .VX = vx, .VY = vy})
        c.Dados.Add(d)
        Return d
    End Function

    Private Shared Sub EvaluarTodo(c As cPilotes)
        PiloteService.EvaluarTodos(c)
        STMService.EvaluarTodos(c)
        DadoChequeosService.EvaluarTodos(c)
    End Sub

    ' ─── (a) Momento residual por dado ──────────────────────────────

    <TestMethod>
    Public Sub DosDadosMismoTipo_CadaUnoConSuMomentoResidual()
        ' Antes se guardaba en TipoDado.Pilotes: el segundo dado pisaba al primero.
        Dim c = Contenedor()
        Dim d1 = AgregarDado(c, "J1", 4000, 200, 0)
        Dim d2 = AgregarDado(c, "J2", 4000, 600, 0)
        EvaluarTodo(c)
        Assert.IsTrue(d1.Beta_M > 0, "El caso base es flexible.")
        Assert.AreEqual(d1.Beta_M * 200 / 4, d1.M_Residual_X_Pilote, 1.0E-6)
        Assert.AreEqual(d2.Beta_M * 600 / 4, d2.M_Residual_X_Pilote, 1.0E-6)

        ' El detalle (función pura) da lo de cada dado, sin importar el orden.
        Dim td = c.TiposDado(0), tp = c.TiposPilote(0)
        Dim f1 = DadoChequeosService.EvaluarFlexoPilotes(d1, td, PiloteService.EvaluarDado(d1, td, tp, c), c)
        Assert.AreEqual(d1.M_Residual_X_Pilote, f1.M_X_Pilote, 1.0E-9)
        Assert.AreEqual(d1.CD_FlexoCompresion, f1.CD_Minimo, 1.0E-9)
        Assert.IsTrue(d1.CD_FlexoCompresion > d2.CD_FlexoCompresion, "Más momento → menor C/D.")
    End Sub

    ' ─── (b) Veredicto único ────────────────────────────────────────

    Private Shared Function DadoConCDs() As Dado
        Return New Dado With {
            .JointLabel = "J1", .NombreTipoDado = "D1",
            .CD_Compresion = 1.5, .CD_Compresion_Estructural = 2.0,
            .CD_STM_Puntal = 1.3, .CD_Punzonamiento = 1.1}
    End Function

    <TestMethod>
    Public Sub Veredicto_PunzonamientoQueFalla_NoCumple()
        Dim d = DadoConCDs()
        Assert.IsTrue(PiloteVeredictoService.Cumple(d))
        d.CD_Punzonamiento = 0.72
        Assert.IsFalse(PiloteVeredictoService.Cumple(d), "Antes salía 'cumple': solo miraba los pilotes.")
        Assert.IsTrue(PiloteVeredictoService.NoCumple(d))
        Assert.AreEqual(0.72, PiloteVeredictoService.PeorCD(d), 1.0E-9)
        Assert.AreEqual("Punzonamiento", PiloteVeredictoService.Gobernante(d))
        Assert.AreEqual("Punzonamiento 0.72", PiloteVeredictoService.TextoNoCumplen(d))
    End Sub

    <TestMethod>
    Public Sub Veredicto_PorGrupo()
        Dim d = DadoConCDs()
        Assert.AreEqual(1.5, PiloteVeredictoService.PeorCD(d, PiloteVeredictoService.eGrupoChequeo.Pilotes), 1.0E-9)
        Assert.AreEqual(1.1, PiloteVeredictoService.PeorCD(d, PiloteVeredictoService.eGrupoChequeo.Dado), 1.0E-9)
    End Sub

    <TestMethod>
    Public Sub Veredicto_CeroEsNoAplica_YSinTipoNoCumple()
        Dim d = DadoConCDs()
        d.CD_Traccion = 0                      ' sin tracción: no aplica
        Assert.IsTrue(PiloteVeredictoService.Cumple(d))
        d.NombreTipoDado = ""
        Assert.IsFalse(PiloteVeredictoService.Cumple(d), "Sin tipo no cuenta como cumplido.")
        Dim vacio As New Dado With {.NombreTipoDado = "D1"}
        Assert.IsFalse(PiloteVeredictoService.Cumple(vacio), "Sin cálculo no cuenta como cumplido.")
        Assert.IsFalse(PiloteVeredictoService.NoCumple(vacio))
    End Sub

    <TestMethod>
    Public Sub Veredicto_IncluyeLateralYDadoCombinado()
        Dim d = DadoConCDs()
        d.CD_Cortante_Pilote = 0.8
        Assert.AreEqual("Cortante en el pilote", PiloteVeredictoService.Gobernante(d))
        d.CD_Cortante_Pilote = 0
        d.CD_Flexion_Combinado = 0.5
        Assert.AreEqual("Flexión dado combinado", PiloteVeredictoService.Gobernante(d))
    End Sub

    ' ─── (c) Carga lateral ──────────────────────────────────────────

    <TestMethod>
    Public Sub PhiVc_PiloteCircular_SegunC11_2()
        Dim tp = Contenedor().TiposPilote(0)        ' D = 0.6 m, f'c = 21
        Dim baseVc = 0.75 * 0.17 * Math.Sqrt(21) * 600 * 480 / 1000.0
        Assert.AreEqual(baseVc, PiloteService.PhiVcPilote(tp, 0), 1.0E-6)
        Dim ag = Math.PI * 600 * 600 / 4
        ' Compresión 1000 kN: factor 1 + Nu/(14·Ag)
        Assert.AreEqual(baseVc * (1 + 1000000.0 / (14 * ag)), PiloteService.PhiVcPilote(tp, 1000), 1.0E-6)
        ' Tracción 500 kN: factor 1 + 0.29·Nu/Ag (Nu < 0)
        Assert.AreEqual(baseVc * (1 - 0.29 * 500000.0 / ag), PiloteService.PhiVcPilote(tp, -500), 1.0E-6)
        ' Tracción enorme: no baja de 0
        Assert.AreEqual(0, PiloteService.PhiVcPilote(tp, -100000), 1.0E-9)
        tp.Tipo = eTipoPilote.Micropilote
        Assert.AreEqual(0, PiloteService.PhiVcPilote(tp, 0), 1.0E-9, "Micropilote: no aplica.")
    End Sub

    <TestMethod>
    Public Sub Lateral_RepartoIgual_YCapacidadGeotecnica()
        ' VX = 300, VY = 400 → V = 500 kN / 4 pilotes = 125 kN; Qlat = 250 → C/D 2.0
        Dim c = Contenedor()
        c.TiposPilote(0).Qlat_Admisible = 250
        Dim d = AgregarDado(c, "J1", 4000, 0, 0, 300, 400)
        EvaluarTodo(c)
        Assert.AreEqual(125, d.Vu_Pilote_Max, 1.0E-9)
        Assert.AreEqual("U1", d.Combo_Gob_Lateral)
        Assert.AreEqual(2.0, d.CD_Lateral, 1.0E-9)
        ' φVc con la axial del pilote (1000 kN de compresión en cada uno)
        Dim esperado = Math.Round(PiloteService.PhiVcPilote(c.TiposPilote(0), 1000) / 125, 2)
        Assert.AreEqual(esperado, d.CD_Cortante_Pilote, 1.0E-9)
    End Sub

    <TestMethod>
    Public Sub Lateral_SinQlat_NoAplica_YSinCortante_NoAplica()
        Dim c = Contenedor()
        Dim d = AgregarDado(c, "J1", 4000, 0, 0, 300, 0)
        EvaluarTodo(c)
        Assert.AreEqual(0, d.CD_Lateral, 1.0E-9, "Qlat = 0: no se chequea.")
        Assert.IsTrue(d.CD_Cortante_Pilote > 0, "El cortante estructural se chequea siempre.")

        Dim c2 = Contenedor()
        Dim d2 = AgregarDado(c2, "J1", 4000, 0, 0)
        EvaluarTodo(c2)
        Assert.AreEqual(0, d2.CD_Cortante_Pilote, 1.0E-9, "Sin fuerza horizontal: no aplica.")
    End Sub

End Class
