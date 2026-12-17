Imports System.IO
Imports System.Linq
Imports System.Runtime.Serialization.Formatters.Binary
Imports ClosedXML.Excel
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO

''' <summary>
''' Refuerzo del pilote, pilas dentro del módulo de Pilotes y combinaciones por
''' familias (2026-12-17).
''' </summary>
<TestClass>
Public Class PilotesPilasTests

    Private Const SERV As String = "1.0CM+1.0CV"
    Private Const SERV_S As String = "1.0CM+0.7SX"
    Private Const DIS As String = "1.2CM+1.6CV"
    Private Const DIS_S As String = "1.2CM+1.0CV+1.0SX"
    Private Const TRAC As String = "0.9CM+1.0SX"

    Private Shared Function Familias() As FamiliasCombinaciones
        Dim f As New FamiliasCombinaciones()
        f.De(eFamiliaCombo.GravServicio).Add(SERV)
        f.De(eFamiliaCombo.SismoServicio).Add(SERV_S)
        f.De(eFamiliaCombo.GravDiseno).Add(DIS)
        f.De(eFamiliaCombo.SismoDiseno).Add(DIS_S)
        f.De(eFamiliaCombo.SismoDiseno).Add(TRAC)
        f.De(eFamiliaCombo.Traccion).Add(TRAC)
        Return f
    End Function

    Private Shared Function TipoPila() As TipoPilote
        Return New TipoPilote With {
            .Nombre = "PL120", .Tipo = eTipoPilote.Pila, .Diametro = 1.2, .Longitud = 12,
            .Fc = 21, .Fy = 420, .NumBarras_Long = 18, .Diametro_Barra_Long = "#7", .Recubrimiento = 0.1,
            .Barra_Transversal = "#4", .Separacion_Transversal = 0.15,
            .DiametroCampana = 2.0, .EsfAdm_Estatico = 900, .EsfAdm_Dinamico = 1200, .Esf_Friccion = 15}
    End Function

    Private Shared Function Contenedor(Optional conFamilias As Boolean = True) As cPilotes
        Dim c As New cPilotes()
        c.TiposPilote.Add(TipoPila())
        c.TiposPilote.Add(New TipoPilote With {
            .Nombre = "PP60", .Tipo = eTipoPilote.Perforado, .Diametro = 0.6, .Longitud = 15,
            .Qc_Admisible = 1000, .Fc = 21, .Fy = 420, .NumBarras_Long = 8, .Diametro_Barra_Long = "#6"})
        Dim td As New TipoDado With {
            .Nombre = "D1", .Espesor = 0.8, .Fc = 21, .Fy = 420, .LadoColumna_X = 0.4, .LadoColumna_Y = 0.4,
            .NumBarras_Inf_X = 10, .Diametro_Barras_Inf_X = "#6", .NumBarras_Inf_Y = 10, .Diametro_Barras_Inf_Y = "#6"}
        For Each p In {(-0.9, -0.9), (0.9, -0.9), (-0.9, 0.9), (0.9, 0.9)}
            td.Pilotes.Add(New PilotePosicion(p.Item1, p.Item2, "PP60"))
        Next
        td.Poligono = PiloteService.GenerarPoligonoRectangular(2.6, 2.6)
        c.TiposDado.Add(td)
        If conFamilias Then c.AplicarFamilias(Familias())
        Return c
    End Function

    Private Shared Sub Combo(d As Dado, nombre As String, fz As Double, mx As Double, my As Double, vx As Double, vy As Double)
        d.Combinaciones.Add(New CombinacionDado With {
            .LoadCase = nombre, .FZ = fz, .MX = mx, .MY = my, .VX = vx, .VY = vy})
    End Sub

    Private Shared Function Apoyo(c As cPilotes, Optional pila As String = "PL120", Optional dado As String = "") As Dado
        Dim d As New Dado With {.JointLabel = "J1", .NombreTipoPila = pila, .NombreTipoDado = dado}
        Combo(d, SERV, 2500, 60, 40, 10, 5)
        Combo(d, SERV_S, 2800, 200, 150, 60, 40)
        Combo(d, DIS, 3600, 90, 60, 15, 8)
        Combo(d, DIS_S, 3200, 300, 400, 90, 60)
        Combo(d, TRAC, -300, 250, 200, 80, 50)
        c.Dados.Add(d)
        Return d
    End Function

    Private Shared Sub Evaluar(c As cPilotes)
        PiloteService.EvaluarTodos(c)
        STMService.EvaluarTodos(c)
        DadoChequeosService.EvaluarTodos(c)
    End Sub

    ' ── Pila directa ──────────────────────────────────────────────

    <TestMethod>
    Public Sub PilaDirecta_MismoResultadoQueElModuloDePilas()
        Dim c = Contenedor()
        Dim d = Apoyo(c)
        Evaluar(c)
        Assert.AreEqual(1, d.Pilas.Count)
        Dim p = d.Pilas(0)

        ' La misma pila, armada como la arma el módulo de Pilas.
        Dim tp = TipoPila()
        Dim e As New Elemento_Pila With {
            .Name_Label = "J1", .Name_Elemento = "PILA-1", .Df = 1.2F, .Dc = 2.0F, .L_Pila = 12, .fc = 21,
            .Opcion_Hueca = "No", .N_Barra_Long = "#7", .Acero_Long = CSng(Funciones_00_Varias.AreaRefuerzo("#7")),
            .Cant_Barras_Long = 18, .N_Barra_Trans = "#4", .Separacion_Trans = 0.15F}
        Dim reac = d.Combinaciones.Select(Function(x) New cCombinacionPila With {
            .JointLabel = "J1", .LoadCase = x.LoadCase, .FZ = CSng(x.FZ), .MX = CSng(x.MX), .MY = CSng(x.MY),
            .FX = CSng(x.VX), .FY = CSng(x.VY)}).ToList()
        PilaService.CalcularPila(e, reac, Familias(), New ParametrosCalculoPila With {
            .Recubrimiento = 0.1F, .Esf_Adm_Est = 900, .Esf_Adm_Din = 1200, .Esf_Friccion = 15})

        Dim pares = {({e.Check1_PsE, p.Check1_PsE}), ({e.Check2_PsD, p.Check2_PsD}), ({e.Check3_PuE, p.Check3_PuE}),
                     ({e.Check4_PuD, p.Check4_PuD}), ({e.Check5_PuT, p.Check5_PuT}), ({e.Relacion_EsfE, p.Relacion_EsfE}),
                     ({e.Relacion_EsfD, p.Relacion_EsfD}), ({e.FactorShear, p.FactorShear}),
                     ({e.Factor_Diagonal, p.Factor_Diagonal}), ({e.Factor_CortesH, p.Factor_CortesH})}
        For i = 0 To pares.Length - 1
            Assert.IsTrue(pares(i)(0) <> 0, $"Chequeo {i + 1}: debe haber valor.")
            Assert.AreEqual(CDbl(pares(i)(0)), CDbl(pares(i)(1)), 0.001, $"Chequeo {i + 1}")
        Next
    End Sub

    <TestMethod>
    Public Sub PilaDirecta_TomaTodoElMomento_YNoTieneChequeosDeDado()
        Dim c = Contenedor()
        Dim d = Apoyo(c)
        Evaluar(c)
        Assert.AreEqual(500, d.Pilas(0).Matriz_MU.Max(), 0.1, "√(300² + 400²)")
        Assert.AreEqual(0.0, d.CD_Flexion_X)
        Assert.AreEqual(0.0, d.CD_Cortante_X)
        Assert.AreEqual(0.0, d.CD_Punz_Pilote)
        Assert.AreEqual(0.0, d.CD_STM_Puntal)
        Assert.IsTrue(d.CD_Pila_Esfuerzos > 0 AndAlso d.CD_Pila_Suelo > 0 AndAlso d.CD_Pila_Cortante > 0 AndAlso d.CD_Pila_Flexo > 0)
        Assert.AreNotEqual("Pendiente", PiloteVeredictoService.Estado(d))
    End Sub

    <TestMethod>
    Public Sub Pila_SinClasificarCombinaciones_QuedaPendiente()
        Dim c = Contenedor(conFamilias:=False)
        Dim d = Apoyo(c)
        Evaluar(c)
        Assert.IsFalse(PiloteVeredictoService.Cumple(d))
        StringAssert.Contains(d.MotivoPendiente, "combinaciones")
    End Sub

    <TestMethod>
    Public Sub CambiarDePilaADado_LimpiaLosResultadosDeLaPila()
        Dim c = Contenedor()
        Dim d = Apoyo(c)
        Evaluar(c)
        DadoVM.Asignar(d, "D1")
        Evaluar(c)
        Assert.IsFalse(d.EsApoyoDirecto())
        Assert.AreEqual(0, d.Pilas.Count)
        Assert.AreEqual(0.0, d.CD_Pila_Suelo)
        Assert.IsTrue(d.CD_Flexion_X > 0)
        DadoVM.Asignar(d, DadoVM.PREFIJO_PILA & "PL120")
        Evaluar(c)
        Assert.AreEqual("", d.NombreTipoDado)
        Assert.AreEqual(0.0, d.CD_Flexion_X)
        Assert.AreEqual(0.0, d.CD_STM_Puntal)
        Assert.AreEqual(0.0, d.CD_STM_Tensor_X)
        Assert.AreEqual(0.0, d.CD_Punzonamiento)
    End Sub

    <TestMethod>
    Public Sub DadoConPilas_RevisaCadaPila()
        Dim c = Contenedor()
        For Each pp In c.TiposDado(0).Pilotes
            pp.NombreTipoPilote = "PL120"
        Next
        Dim d = Apoyo(c, pila:="", dado:="D1")
        Evaluar(c)
        Assert.AreEqual(4, d.Pilas.Count)
        ' Suma de axiales de servicio = carga del apoyo (más el peso del dado, si se incluye).
        Assert.IsTrue(d.Pilas.All(Function(p) p.Check1_PsE > 0))
        Assert.AreEqual(40, FilaChequeoPila.De(d).Count)
    End Sub

    ' ── Servicio y diseño ────────────────────────────────────────

    <TestMethod>
    Public Sub Qc_SeComparaConServicio_YLoEstructuralConDiseno()
        Dim c = Contenedor()
        c.UsarPesoEstabilizante = False
        Dim d As New Dado With {.JointLabel = "J1", .NombreTipoDado = "D1"}
        Combo(d, SERV, 3000, 0, 0, 0, 0)
        Combo(d, DIS, 4400, 0, 0, 0, 0)
        c.Dados.Add(d)
        Evaluar(c)
        Assert.AreEqual(1000 / 750, d.CD_Compresion, 0.006)
        Assert.AreEqual(1100, d.Pu_Pilote_Max, 0.01)
        Assert.AreEqual(SERV, d.Combo_Gob_Servicio)
    End Sub

    <TestMethod>
    Public Sub SinFamilias_UsaLaListaDeAntesParaTodo()
        Dim c = Contenedor(conFamilias:=False)
        c.UsarPesoEstabilizante = False
        Dim d As New Dado With {.JointLabel = "J1", .NombreTipoDado = "D1"}
        Combo(d, SERV, 3000, 0, 0, 0, 0)
        Combo(d, DIS, 4400, 0, 0, 0, 0)
        c.Dados.Add(d)
        Evaluar(c)
        Assert.AreEqual(1000 / 1100, d.CD_Compresion, 0.006)
    End Sub

    ' ── Refuerzo del pilote ──────────────────────────────────────

    <TestMethod>
    Public Sub RefuerzoPorDefinir_QuedaPendiente_SinChequeosEstructurales()
        Dim c = Contenedor()
        c.BuscarTipoPilote("PP60").RefuerzoPorDefinir = True
        Dim d = Apoyo(c, pila:="", dado:="D1")
        Evaluar(c)
        Assert.AreEqual(0.0, d.CD_Compresion_Estructural)
        Assert.AreEqual(0.0, d.CD_Cortante_Pilote)
        Assert.AreEqual(0.0, d.CD_FlexoCompresion)
        Assert.IsFalse(PiloteVeredictoService.Cumple(d))
        StringAssert.Contains(d.MotivoPendiente, "PP60")
    End Sub

    <TestMethod>
    Public Sub EditarElRefuerzo_LoDaPorDefinido()
        Dim vm As New TipoPiloteVM(New TipoPilote With {.RefuerzoPorDefinir = True, .Diametro = 0.6})
        Assert.IsFalse(vm.RefuerzoDefinido)
        vm.NumBarras_Long = 8
        Assert.IsTrue(vm.RefuerzoDefinido)
        StringAssert.Contains(vm.ResumenRefuerzo, "Cuantía")
    End Sub

    <TestMethod>
    Public Sub Estribos_AumentanElCortanteDelPilote()
        Dim tp = Contenedor().BuscarTipoPilote("PP60")
        Assert.AreEqual(0.0, PiloteService.PhiVsPilote(tp))
        tp.Separacion_Transversal = 0.1
        ' 0.75 · 2·71 mm² · 420 · 0.8·600 mm / 100 mm
        Assert.AreEqual(0.75 * 2 * Funciones_00_Varias.AreaRefuerzo("#3") * 420 * 480 / 100 / 1000, PiloteService.PhiVsPilote(tp), 0.5)
    End Sub

    <TestMethod>
    Public Sub Flexo_MiraTodasLasCombinaciones_NoSoloLaDeMasAxial()
        Dim c = Contenedor()
        c.TiposDado(0).Pilotes.Clear()
        c.TiposDado(0).Pilotes.Add(New PilotePosicion(0, 0, "PP60"))
        Dim d As New Dado With {.JointLabel = "J1", .NombreTipoDado = "D1"}
        Combo(d, DIS, 2000, 10, 0, 0, 0)
        Combo(d, DIS_S, 300, 0, 400, 0, 0)
        c.Dados.Add(d)
        Evaluar(c)
        Assert.AreEqual(DIS_S, d.Combo_Gob_Flexo)
        Assert.IsTrue(d.CD_FlexoCompresion > 0 AndAlso d.CD_FlexoCompresion < 1,
                      "P bajo y M alto gobierna: " & d.CD_FlexoCompresion)
    End Sub

    ' ── C/D por combinación en el diagrama ───────────────────────

    Private Shared Function Demanda(p As Double, m As Double) As PiloteService.DemandaPMPilote
        Return New PiloteService.DemandaPMPilote With {.Pu_kN = p, .Mu_kNm = m}
    End Function

    <TestMethod>
    Public Sub CDPorCombinacion_HorizontalDiagonalYElMenor()
        Dim tp = Contenedor().BuscarTipoPilote("PP60")
        Dim di = PiloteService.DiagramaInteraccionPilote(tp)
        ' Un punto que está justo sobre la curva da 1.00 en las dos lecturas.
        Dim k = di.PhiPn.Count \ 2
        Dim borde = Demanda(di.PhiPn(k), di.PhiMn(k))
        Dim doble = Demanda(di.PhiPn(k) / 2, di.PhiMn(k) / 2)
        Dim axial = Demanda(di.PhiP0 / 2, 0)
        Dim tira = Demanda(di.PhiPmin / 2, 0)
        Dim fuera = Demanda(di.PhiP0 * 1.25, 50)
        Dim l = {borde, doble, axial, tira, fuera}.ToList()
        PiloteService.CalcularCDDemandas(l, tp, di)
        Assert.AreEqual(1.0, borde.CD_Horizontal, 0.011)
        Assert.AreEqual(1.0, borde.CD_Diagonal, 0.011)
        Assert.AreEqual(2.0, doble.CD_Diagonal, 0.011)
        Assert.AreEqual(0.0, axial.CD_Horizontal, "Sin momento no hay corte horizontal.")
        Assert.AreEqual(2.0, axial.CD, 0.011)
        Assert.AreEqual(2.0, tira.CD, 0.011)
        Assert.AreEqual(0.01, fuera.CD, 0.0001, "Axial fuera del diagrama no cumple.")
        Assert.AreEqual(0.8, fuera.CD_Diagonal, 0.011)
        For Each q In l
            Assert.AreEqual(PiloteService.MinPositivo({q.CD_Horizontal, q.CD_Diagonal}), q.CD, 0.0001)
        Next
    End Sub

    ''' <summary>La tabla del diagrama y el veredicto de la pila tienen que dar el mismo C/D.</summary>
    <TestMethod>
    Public Sub CDPorCombinacion_CoincideConElVeredicto_PilaYPilote()
        For Each caso In {({800.0, 300.0}), ({2500.0, 900.0}), ({-200.0, 150.0}), ({100.0, 1200.0}), ({6000.0, 200.0})}
            For Each esPila In {True, False}
                Dim c = Contenedor()
                Dim tp = c.BuscarTipoPilote(If(esPila, "PL120", "PP60"))
                Dim d = Apoyo(c, pila:="", dado:="D1")
                c.TiposDado(0).Pilotes.Clear()
                c.TiposDado(0).Pilotes.Add(New PilotePosicion(0, 0, tp.Nombre))
                d.Combinaciones.Clear()
                Combo(d, DIS, caso(0), caso(1), 0, 0, 0)
                Combo(d, DIS_S, caso(0) / 2, caso(1) * 0.8, caso(1) * 0.3, 0, 0)
                Evaluar(c)
                Dim td = PiloteService.DadoDeCalculo(d, c)
                Dim l = PiloteService.DemandasPilote(d, td, PiloteService.EvaluarDado(d, td, tp, c), c, 0)
                PiloteService.CalcularCDDemandas(l, tp, PiloteService.DiagramaInteraccionPilote(tp))
                Dim veredicto = If(esPila, d.CD_Pila_Flexo, d.CD_FlexoCompresion)
                Assert.AreEqual(2, l.Count)
                Assert.AreEqual(veredicto, l.Min(Function(q) q.CD), 0.0051, $"P {caso(0)} M {caso(1)} pila {esPila}")
            Next
        Next
    End Sub

    ''' <summary>El diagrama sigue al tipo: más barras, más momento resistente.</summary>
    <TestMethod>
    Public Sub Detalle_DiagramaDelPiloteDefinido_YOrdenPorCD()
        Dim c = Contenedor()
        Dim d = Apoyo(c, pila:="PL120", dado:="")
        Evaluar(c)
        Dim antes = New DadoDetalleVM(d, c)
        Assert.IsTrue(antes.DI_CDMinimo > 0)
        Assert.AreEqual(antes.DI_CDMinimo, antes.DemandasDI.First().CD, 0.0001)
        Assert.AreSame(antes.DemandasDI.First(), antes.DemandaSeleccionada)
        c.BuscarTipoPilote("PL120").NumBarras_Long += 10
        Dim despues = New DadoDetalleVM(d, c)
        Assert.IsTrue(despues.DIPilote.PhiMn.Max() > antes.DIPilote.PhiMn.Max())
    End Sub

    ' ── Módulo de Pilas: signo del axial y tracción ──────────────

    <TestMethod>
    Public Sub CortantePila_CompresionNoReduce_TraccionSi()
        Dim fn = Function(nu As Single) CSng(PilaService.ShearCheck(1.0F, 21, 420, 0, "#3",
                     New List(Of Single) From {100}, New List(Of Single) From {0}, New List(Of Single) From {nu}, "No", 0)(1, 4))
        Assert.AreEqual(fn(0), fn(2000), 0.001F) ' φVc con tope en 0.17·√fc·Ag; antes bajaba
        Assert.IsTrue(fn(-500) < fn(0))
        Assert.IsTrue(fn(-1.0E+6F) >= 0)
    End Sub

    <TestMethod>
    Public Sub CortantePila_UsaLaResultante()
        Dim r = PilaService.ShearCheck(1.0F, 21, 420, 0, "#3", New List(Of Single) From {300},
                                       New List(Of Single) From {400}, New List(Of Single) From {0}, "No", 0)
        Assert.AreEqual(500.0, CDbl(r(1, 5)), 0.01)
    End Sub

    <TestMethod>
    Public Sub CortantePilaHueca_AnilloConDosParedes()
        Dim V = New List(Of Single) From {100}
        Dim r = PilaService.ShearCheck(2.0F, 21, 420, 0, "#3", V, New List(Of Single) From {0},
                                       New List(Of Single) From {0}, "Si", 0.3F)
        ' 0.75 · 0.17 · √21 · (2·0.3) · (0.8·2.0)
        Assert.AreEqual(0.75 * 0.17 * Math.Sqrt(21) * 0.6 * 1.6 * 1000, CDbl(r(1, 7)), 0.5)
    End Sub

    ''' <summary>Anillo contra una integración por franjas independiente.</summary>
    <TestMethod>
    Public Sub DiagramaHueco_CoincideConIntegracionNumerica()
        Dim D = 2.0, di = 1.4, fc = 21.0, fy = 420.0
        Dim barras = PilaService.BarrasCirculares(CSng(D), 0.1F, "#8", 20)
        Dim res = DI_Circular10(CSng(D), barras, CSng(fc), CSng(fy), 200000, 0, False, CSng(di))
        Dim ast = barras.Sum(Function(b) CDbl(b.Asb)) / 1000000.0
        Dim ag = Math.PI * (D * D - di * di) / 4
        Assert.AreEqual((0.85 * fc * (ag - ast) + fy * ast) * 1000, CDbl(res.P0), 5)

        For Each c In {0.3, 0.6, 1.0, 1.5}
            Dim y0 = D / 2 - 0.85 * c, n = 20000, h = (D / 2 - y0) / n, pn = 0.0, mn = 0.0
            For i = 0 To n - 1
                Dim y = y0 + (i + 0.5) * h
                Dim b = 2 * Math.Sqrt(Math.Max(0, D * D / 4 - y * y)) - 2 * Math.Sqrt(Math.Max(0, di * di / 4 - y * y))
                pn += 0.85 * fc * b * h * 1000 : mn += 0.85 * fc * b * h * y * 1000
            Next
            For Each b In barras
                Dim prof = D / 2 - b.Coordenada_Y
                Dim fs = Math.Max(-fy, Math.Min(fy, 200000 * 0.003 * (c - prof) / c))
                Dim f = (fs - If(prof < c, 0.85 * fc, 0)) * b.Asb / 1000
                pn += f : mn += f * b.Coordenada_Y
            Next
            ' Mn del diagrama interpolado en ese Pn.
            Dim k = Enumerable.Range(1, res.Pn.Count - 2).First(Function(j) res.Pn(j) >= pn AndAlso res.Pn(j + 1) <= pn)
            Dim s = (res.Pn(k) - pn) / (res.Pn(k) - res.Pn(k + 1))
            Assert.AreEqual(mn, res.Mn(k) + s * (res.Mn(k + 1) - res.Mn(k)), mn * 0.005, $"c = {c}")
        Next
    End Sub

    <TestMethod>
    Public Sub PilaHueca_TieneMenosCapacidadQueLaMaciza()
        Dim hacer = Function(hueca As String, t As Single) As Elemento_Pila
                        Dim e As New Elemento_Pila With {
                            .Name_Label = "J1", .Df = 2.0F, .Dc = 2.0F, .L_Pila = 10, .fc = 21, .Opcion_Hueca = hueca, .Esp_Anillo = t,
                            .N_Barra_Long = "#8", .Acero_Long = 510, .Cant_Barras_Long = 24, .N_Barra_Trans = "#4", .Separacion_Trans = 0.15F}
                        PilaService.CalcularPila(e, New List(Of cCombinacionPila) From {
                            New cCombinacionPila With {.JointLabel = "J1", .LoadCase = DIS, .FZ = 9000, .MX = 1500, .MY = 0, .FX = 300, .FY = 0}},
                            Familias(), New ParametrosCalculoPila())
                        Return e
                    End Function
        Dim m = hacer("No", 0), h = hacer("Si", 0.3F)
        Assert.IsTrue(h.F_Diagonal_Efectivo > 0 AndAlso h.F_Diagonal_Efectivo < m.F_Diagonal_Efectivo)
        Assert.IsTrue(h.FactorShear > 0 AndAlso h.FactorShear < m.FactorShear)
        Assert.IsTrue(h.Check3_PuE < m.Check3_PuE)
        Assert.IsFalse(PilaService.EspesorAnilloValido(2, "Si", 0))
        Assert.IsFalse(PilaService.EspesorAnilloValido(2, "Si", 1))
    End Sub

    ' ── Combinaciones por familias ───────────────────────────────

    <TestMethod>
    Public Sub Proponer_LeeLosCoeficientes()
        Dim en = Function(n As String) String.Join(",", CombinacionesFamiliasService.Proponer(n).Select(Function(f) f.ToString()))
        Assert.AreEqual("GravServicio", en(SERV))
        Assert.AreEqual("SismoServicio", en(SERV_S))
        Assert.AreEqual("GravDiseno", en(DIS))
        Assert.AreEqual("SismoDiseno", en(DIS_S))
        Assert.AreEqual("SismoDiseno,Traccion", en(TRAC))
        Assert.AreEqual("", en("COMBO RARO"))
    End Sub

    <TestMethod>
    Public Sub Pilas_FamiliasIdaYVuelta()
        Dim p As New cPilas()
        p.AplicarFamilias(Familias())
        Dim f = p.Familias()
        For Each fam In FamiliasCombinaciones.Todas
            CollectionAssert.AreEqual(Familias().De(fam), f.De(fam), fam.ToString())
        Next
    End Sub

    ' ── Persistencia, deshacer y Excel ───────────────────────────

    <TestMethod>
    Public Sub Persistencia_ConservaPilaFamiliasYRefuerzo()
        Dim c = Contenedor()
        Apoyo(c)
        Evaluar(c)
        Dim bf As New BinaryFormatter()
        Dim c2 As cPilotes
        Using ms As New MemoryStream()
            bf.Serialize(ms, c)
            ms.Position = 0
            c2 = CType(bf.Deserialize(ms), cPilotes)
        End Using
        Assert.IsTrue(c2.TieneFamilias())
        Assert.IsTrue(c2.Dados(0).EsApoyoDirecto())
        Assert.AreEqual(2.0, c2.TiposPilote(0).DiametroCampana)
        Assert.IsFalse(c2.TiposPilote(0).RefuerzoPorDefinir)
    End Sub

    <TestMethod>
    Public Sub ResultadosDeVersionAnterior_SeAdvierten_HastaRecalcular()
        Dim c = Contenedor()
        Assert.IsFalse(c.ResultadosDesactualizados(), "Sin resultados no hay nada que advertir.")
        Apoyo(c)
        Evaluar(c)
        Assert.IsFalse(c.ResultadosDesactualizados())
        c.VersionCalculo = 0    ' así abre un .esm anterior
        Assert.IsTrue(c.ResultadosDesactualizados())
        Evaluar(c)
        Assert.IsFalse(c.ResultadosDesactualizados())

        Dim p As New cPilas()
        p.ListaElementos.Add(New Elemento_Pila())
        Assert.IsFalse(p.ResultadosDesactualizados(), "Pila importada sin calcular.")
        p.ListaElementos(0).Matriz_DI_PhiPn.Add(1)
        Assert.IsTrue(p.ResultadosDesactualizados())
        p.VersionCalculo = PilaService.VERSION_CALCULO
        Assert.IsFalse(p.ResultadosDesactualizados())
    End Sub

    <TestMethod>
    Public Sub Deshacer_DevuelveLaCimentacion()
        Dim c = Contenedor()
        Dim d = Apoyo(c, pila:="", dado:="D1")
        Dim h As New PilotesHistorial()
        h.Registrar(c, "x")
        DadoVM.Asignar(d, DadoVM.PREFIJO_PILA & "PL120")
        h.Deshacer(c)
        Assert.AreEqual("D1", d.NombreTipoDado)
        Assert.AreEqual("", d.NombreTipoPila)
    End Sub

    <TestMethod>
    Public Sub Excel_HojaPilas_UnaFilaPorChequeo()
        Dim c = Contenedor()
        Apoyo(c)
        Evaluar(c)
        Dim ruta = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") & ".xlsx")
        Try
            Dim r = PiloteReporteExcelService.Exportar(c, Nothing, ruta)
            Assert.IsTrue(r.Exito, r.Mensaje)
            Using wb As New XLWorkbook(ruta)
                Dim ws = wb.Worksheet("Pilas")
                Assert.AreEqual(11, ws.LastRowUsed().RowNumber())
            End Using
        Finally
            If File.Exists(ruta) Then File.Delete(ruta)
        End Try
    End Sub

End Class
