Imports System.Collections.Generic
Imports System.Linq
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO
Imports ARCO.LaboratorioEB

''' <summary>
''' Laboratorio de elementos de borde (experimental). Casos de referencia del
''' documento docs/laboratorio-eb.md: 10 pisos × 3.00 m, lw = 4.00 m, δ = 0.285 m.
''' </summary>
<TestClass>
Public Class LaboratorioEBTests

    Private Shared ReadOnly U_CASO_B As Double() = {0.0, 0.0074, 0.0294, 0.0584, 0.0888, 0.1202, 0.1523, 0.185, 0.2181, 0.2515, 0.285}

    Private Shared Function MuroReferencia(Optional u As Double() = Nothing, Optional cnomBase As Double = Double.NaN) As MuroLab
        Dim m As New MuroLab With {.Nombre = "MR-1"}
        For i = 0 To 10
            m.Niveles.Add(New NivelLab With {.Nombre = $"N{i}", .Z = 3.0 * i, .Lw = 4.0,
                                             .U = If(u Is Nothing, Double.NaN, u(i))})
        Next
        m.Niveles(0).Cnom = cnomBase
        Return m
    End Function

    Private Shared Function MuroDesdeFuncion(zs As Double(), f As Func(Of Double, Double)) As MuroLab
        Dim m As New MuroLab
        For Each z In zs
            m.Niveles.Add(New NivelLab With {.Nombre = $"z{z}", .Z = z, .Lw = 4.0, .U = f(z), .Cnom = 1.0})
        Next
        Return m
    End Function

    ' ── Caso A — NSR-10 ─────────────────────────────────────────────────

    <TestMethod>
    Public Sub CasoA_NSR10_ClimEIndice()
        Dim m = MuroReferencia(U_CASO_B, 1.35)
        Dim r = New MetodoA_NSR10().Evaluar(m, New ParametrosLabEB())
        Assert.AreEqual(0.701754386, r.Niveles(0).Clim, 0.000000001)
        Assert.AreEqual(1.92375, r.Niveles(0).Indice, 0.00001)
        Assert.AreEqual(EstadoEval.Excede, r.Niveles(0).Estado)
        Assert.IsTrue(r.Niveles(0).EsSeccionCritica)
        Assert.IsFalse(r.Niveles(3).EsSeccionCritica)
        Assert.AreEqual(ClaseMetodo.Normativo, r.Clase)
    End Sub

    <TestMethod>
    Public Sub CasoA_DerivaMinima_Gobierna()
        Dim m = MuroReferencia(U_CASO_B.Select(Function(x) x * 0.1).ToArray(), 0.5)  ' δ/H = 0.00095
        Dim r = New MetodoA_NSR10().Evaluar(m, New ParametrosLabEB())
        Assert.AreEqual(4.0 / (600 * 0.007), r.Niveles(0).Clim, 0.0000001)
    End Sub

    ' ── Caso B — diferencias finitas ────────────────────────────────────

    <TestMethod>
    Public Sub CasoB_CurvaturasNiveles1y2()
        Dim r = New MetodoD_CurvaturaDesplazamientos().Evaluar(MuroReferencia(U_CASO_B), New ParametrosLabEB())
        Assert.AreEqual(0.001622222, r.Niveles(1).Magnitud, 0.000000001)
        Assert.AreEqual(1.849315, r.Niveles(1).Clim, 0.000001)
        Assert.AreEqual(0.000777778, r.Niveles(2).Magnitud, 0.000000001)
        Assert.AreEqual(3.857143, r.Niveles(2).Clim, 0.000001)
        Assert.AreEqual(2 * 0.0074 / 9, r.Niveles(0).Magnitud, 0.000000001, "base empotrada")
        Assert.IsTrue(Double.IsNaN(r.Niveles(10).Magnitud), "cubierta sin diferencia central")
        Assert.AreEqual(EstadoEval.NoEvaluable, r.Niveles(10).Estado)
    End Sub

    ' ── Caso C — reconstrucción paramétrica ─────────────────────────────

    <TestMethod>
    Public Sub CasoC_ReconstruccionAlcanzaElObjetivo()
        Dim p As New ParametrosLabEB With {.DeltaObjetivo = 0.285, .Lp = 2.0, .FraccionPlastica = 0.65}
        Dim r = New MetodoF_Reconstruccion().Evaluar(MuroReferencia(cnomBase:=1.35), p)
        Assert.AreEqual(0.0003325, r.Parametros("φe0"), 0.0000000001)
        Assert.AreEqual(0.00631534, r.Parametros("φp0"), 0.00000001)
        Assert.AreEqual(0.00664784, r.Niveles(0).Magnitud, 0.00000001)
        Assert.AreEqual(0.45127, r.Niveles(0).Clim, 0.00001)
        Assert.AreEqual(0.285, r.Parametros("u cubierta reconstruido"), 0.285 * 0.0001)
        Assert.AreEqual(0, r.Advertencias.Count, String.Join(" | ", r.Advertencias))
        Assert.AreEqual(TipoC.Nominal, r.Niveles(0).TipoC)
        Assert.IsTrue(r.Niveles(0).Advertencias.Any(Function(a) a.Contains("aproximado")), "Cnom contra Clim,φ se marca como indicador")
    End Sub

    <TestMethod>
    Public Sub CasoC_FormaUniforme_TambienCierra()
        Dim mf As New MetodoF_Reconstruccion With {.Forma = FormaCurvaturaPlastica.Uniforme}
        Dim r = mf.Evaluar(MuroReferencia(), New ParametrosLabEB With {.DeltaObjetivo = 0.285, .Lp = 2.0})
        Assert.AreEqual(0.285, r.Parametros("u cubierta reconstruido"), 0.285 * 0.0001)
    End Sub

    ' ── Sección 13 — cinemática ─────────────────────────────────────────

    <TestMethod>
    Public Sub RotacionRigida_CurvaturaNula_AunqueHayaDeriva()
        Dim m = MuroDesdeFuncion({0, 3, 6, 9, 12}, Function(z) 0.004 * z)
        Dim r = New MetodoD_CurvaturaDesplazamientos().Evaluar(m, New ParametrosLabEB With {.Base = TratamientoBase.Extrapolado})
        For i = 0 To 3
            Assert.AreEqual(0.0, r.Niveles(i).Magnitud, 0.000000000001)
            Assert.IsTrue(Double.IsPositiveInfinity(r.Niveles(i).Clim))
            Assert.AreEqual(0.0, r.Niveles(i).Indice)
        Next
        Dim d = New MetodoC_Deriva().Evaluar(m, New ParametrosLabEB())
        Assert.AreEqual(0.004, d.Niveles(1).Magnitud, 0.000000001, "hay deriva")
    End Sub

    <TestMethod>
    Public Sub CurvaturaConstante_AlturasVariables_SeRecupera()
        Const PHI As Double = 0.0012
        Dim m = MuroDesdeFuncion({0, 4.5, 7.5, 10.2, 13.0, 16.4}, Function(z) PHI * z * z / 2)
        Dim r = New MetodoD_CurvaturaDesplazamientos().Evaluar(m, New ParametrosLabEB())
        For i = 0 To 4
            Assert.AreEqual(PHI, r.Niveles(i).Magnitud, 0.000000001, $"nivel {i}")
        Next
    End Sub

    <TestMethod>
    Public Sub CurvaturaTriangular_Uniforme_SeRecuperaExacta()
        ' φ = φ0(1 − z/H) → u cúbica; la diferencia central uniforme es exacta para cúbicas.
        Const H As Double = 30, PHI0 As Double = 0.002
        Dim u = Function(z As Double) PHI0 * (z * z / 2 - z * z * z / (6 * H))
        Dim m = MuroDesdeFuncion(Enumerable.Range(0, 11).Select(Function(i) 3.0 * i).ToArray(), u)
        Dim r = New MetodoD_CurvaturaDesplazamientos().Evaluar(m, New ParametrosLabEB())
        For i = 1 To 9
            Assert.AreEqual(PHI0 * (1 - 3.0 * i / H), r.Niveles(i).Magnitud, 0.0000000001, $"nivel {i}")
        Next
    End Sub

    <TestMethod>
    Public Sub DesplazamientoNulo()
        Dim m = MuroDesdeFuncion({0, 3, 6, 9}, Function(z) 0.0)
        Dim p As New ParametrosLabEB()
        Dim d = New MetodoD_CurvaturaDesplazamientos().Evaluar(m, p)
        Assert.IsTrue(Double.IsPositiveInfinity(d.Niveles(1).Clim))
        Dim a = New MetodoA_NSR10().Evaluar(m, p)
        Assert.AreEqual(4.0 / (600 * 0.007), a.Niveles(0).Clim, 0.0000001, "δu = 0 → mínimo normativo")
        Dim b = New MetodoB_AlturaRestante().Evaluar(m, p)
        Assert.AreEqual(4.0 / (600 * 0.007), b.Niveles(0).Clim, 0.0000001)
    End Sub

    <TestMethod>
    Public Sub CurvaturaCasiCero_NoGobierna()
        Dim m = MuroDesdeFuncion({0, 3, 6, 9}, Function(z) 0.00000000001 * z * z)
        Dim r = New MetodoD_CurvaturaDesplazamientos().Evaluar(m, New ParametrosLabEB())
        Assert.IsTrue(Double.IsPositiveInfinity(r.Niveles(1).Clim))
    End Sub

    <TestMethod>
    Public Sub CambioDeSentido_UsaMagnitud()
        Dim pos = New MetodoD_CurvaturaDesplazamientos().Evaluar(MuroReferencia(U_CASO_B), New ParametrosLabEB())
        Dim neg = New MetodoD_CurvaturaDesplazamientos().Evaluar(MuroReferencia(U_CASO_B.Select(Function(x) -x).ToArray()), New ParametrosLabEB())
        Assert.AreEqual(-pos.Niveles(2).Magnitud, neg.Niveles(2).Magnitud, 0.000000000001)
        Assert.AreEqual(pos.Niveles(2).Clim, neg.Niveles(2).Clim, 0.000000001)
    End Sub

    <TestMethod>
    Public Sub CambioDeSeccion_ClimSigueAlLwDeCadaNivel()
        Dim m = MuroReferencia(U_CASO_B)
        For i = 5 To 10 : m.Niveles(i).Lw = 3.0 : Next
        Dim r = New MetodoA_NSR10().Evaluar(m, New ParametrosLabEB())
        Assert.AreEqual(r.Niveles(0).Clim * 0.75, r.Niveles(6).Clim, 0.000000001)
    End Sub

    <TestMethod>
    Public Sub AlturaRestante_y_Deriva_CubiertaNoEvaluable()
        Dim m = MuroReferencia(U_CASO_B)
        Dim b = New MetodoB_AlturaRestante().Evaluar(m, New ParametrosLabEB())
        Assert.AreEqual(EstadoEval.NoEvaluable, b.Niveles(10).Estado)
        Assert.AreEqual((0.285 - 0.0074) / 27.0, b.Niveles(1).Magnitud, 0.000000001)
        Dim c = New MetodoC_Deriva().Evaluar(m, New ParametrosLabEB())
        Assert.AreEqual(EstadoEval.NoEvaluable, c.Niveles(10).Estado)
        Assert.AreEqual(ClaseMetodo.Investigacion, c.Clase)
    End Sub

    <TestMethod>
    Public Sub DatosIncompletos_TodoGris()
        Dim m = MuroReferencia()   ' sin desplazamientos
        For Each met In {CType(New MetodoB_AlturaRestante(), IMetodoEB), New MetodoC_Deriva(), New MetodoD_CurvaturaDesplazamientos()}
            Dim r = met.Evaluar(m, New ParametrosLabEB())
            Assert.IsTrue(r.Niveles.All(Function(n) n.Estado = EstadoEval.NoEvaluable), met.Id)
            Assert.IsTrue(r.Advertencias.Count > 0, met.Id)
        Next
        Dim sinLw = MuroReferencia(U_CASO_B) : sinLw.Niveles(4).Lw = Double.NaN
        Assert.IsTrue(New MetodoA_NSR10().Evaluar(sinLw, New ParametrosLabEB()).Niveles.All(Function(n) n.Estado = EstadoEval.NoEvaluable))
    End Sub

    <TestMethod>
    Public Sub IndicesSinC_NoEvaluables()
        Dim r = New MetodoA_NSR10().Evaluar(MuroReferencia(U_CASO_B), New ParametrosLabEB())
        Assert.AreEqual(EstadoEval.NoEvaluable, r.Niveles(0).Estado, "sin Cnom no se inventa un índice")
        Assert.IsFalse(Double.IsNaN(r.Niveles(0).Clim), "pero el Clim sí se muestra")
    End Sub

    <TestMethod>
    Public Sub UmbralAlerta_Configurable()
        Dim n As New ResultadoNivelLab With {.C = 0.95, .Clim = 1.0, .TipoC = TipoC.Nominal}
        ReglasLab.Calificar(n, 0.9) : Assert.AreEqual(EstadoEval.Alerta, n.Estado)
        ReglasLab.Calificar(n, 0.97) : Assert.AreEqual(EstadoEval.Cumple, n.Estado)
    End Sub

    ' ── Método E — rotaciones ───────────────────────────────────────────

    <TestMethod>
    Public Sub Rotaciones_PlanoExacto_y_RotacionRigida()
        Dim m = MuroReferencia()
        For i = 0 To 10
            Dim th = 0.001   ' rotación rígida constante
            m.Niveles(i).NodosV = {-2.0, -1.0, 0.0, 1.0, 2.0}.Select(Function(x) (x, 0.0005 + th * x)).ToList()
        Next
        Dim r = New MetodoE_CurvaturaRotaciones().Evaluar(m, New ParametrosLabEB())
        Assert.AreEqual(0.001, r.Niveles(3).Intermedios("θ"), 0.000000000001)
        Assert.AreEqual(1.0, r.Niveles(3).Intermedios("R²"), 0.000000001)
        Assert.AreEqual(0.0, r.Niveles(3).Magnitud, 0.000000000001)
        Assert.IsTrue(Double.IsPositiveInfinity(r.Niveles(3).Clim))
    End Sub

    <TestMethod>
    Public Sub Rotaciones_CurvaturaPromedio_y_SeccionNoPlana()
        Dim m = MuroReferencia()
        For i = 0 To 10
            Dim th = 0.0002 * i
            m.Niveles(i).NodosV = {-2.0, 0.0, 2.0}.Select(Function(x) (x, th * x)).ToList()
        Next
        m.Niveles(4).NodosV = {(-2.0, 0.0), (-1.0, 0.004), (1.0, -0.004), (2.0, 0.0)}.ToList()
        Dim r = New MetodoE_CurvaturaRotaciones().Evaluar(m, New ParametrosLabEB())
        Assert.AreEqual(0.0002 / 3.0, r.Niveles(1).Magnitud, 0.000000000001)
        Assert.IsTrue(r.Niveles(4).Advertencias.Any(Function(a) a.Contains("planas")))
    End Sub

    ' ── Método G — fibras extremas ──────────────────────────────────────

    <TestMethod>
    Public Sub Fibras_CasosDeEjeNeutro()
        Dim f = EstadoFibras.Evaluar(-0.0005, 0.001, 4.0, 0.003)
        Assert.AreEqual(0.0015, f.EpsCompresion, 0.0000000001)
        Assert.AreEqual(0.0025, f.EpsTraccion, 0.0000000001)
        Assert.AreEqual(1.5, f.C, 0.0000001)
        Assert.AreEqual("Derecho", f.BordeComprimido)
        Assert.AreEqual(0.5, f.IDeps, 0.0000001)

        Dim comp = EstadoFibras.Evaluar(0.003, 0.0005, 4.0, 0.003)
        Assert.IsTrue(comp.C > 4.0, "eje neutro fuera de la sección")
        Assert.AreEqual(0.0, comp.EpsTraccion)

        Dim trac = EstadoFibras.Evaluar(-0.004, 0.0005, 4.0, 0.003)
        Assert.AreEqual(0.0, trac.EpsCompresion, "tracción alta NO es demanda de compresión")
        Assert.AreEqual(0.0, trac.IDeps)

        Dim nula = EstadoFibras.Evaluar(0.0004, 0.0, 4.0, 0.003)
        Assert.IsTrue(Double.IsPositiveInfinity(nula.C))

        Dim izq = EstadoFibras.Evaluar(0.0, -0.001, 4.0, 0.003)
        Assert.AreEqual("Izquierdo", izq.BordeComprimido)
    End Sub

    ' ── Análisis seccional ──────────────────────────────────────────────

    Private Shared Function SeccionManual() As SeccionMuroLab
        Return SeccionMuroLab.Rectangular(0.25, 4.0, 28, 420, 0.04, "#6", {0.05, 0.15, 0.25}, "#4", 0.25, 1.5)
    End Function

    <TestMethod>
    Public Sub Seccion_Cnom_CoincideConElCalculoAMano()
        ' docs/laboratorio-eb.md §4.4: c = 0.80736 m, Mn = 9804.9 kN·m para Pu = 3000 kN
        Dim s = SeccionManual()
        Assert.AreEqual(38, s.Barras.Count)
        Dim r = s.Cnom(3000, True)
        Assert.IsTrue(r.Convergio, r.Mensaje)
        Assert.AreEqual(0.80736, r.C, 0.0005)
        Assert.AreEqual(9804.9, r.M, 5.0)
        Assert.AreEqual(r.C, s.Cnom(3000, False).C, 0.0001, "sección simétrica: mismo c en los dos bordes")
        Assert.AreEqual(0.4074, DetalladoEBLab.LongitudHorizontal(r.C, 4.0), 0.0005)
    End Sub

    <TestMethod>
    Public Sub Seccion_Cdemanda_EquilibraYEsConsistente()
        Dim s = SeccionManual()
        Dim d1 = s.Cdemanda(3000, 0.0005, True)
        Assert.IsTrue(d1.Convergio, d1.Mensaje)
        Assert.AreEqual(0.0005 * d1.C, d1.EpsConcreto, 0.0000001)
        Dim d2 = s.Cdemanda(5000, 0.0005, True)
        Assert.IsTrue(d2.C > d1.C, "más compresión → eje neutro más profundo")
        Assert.IsFalse(s.Cdemanda(3000, 0.0, True).Convergio, "φ = 0: no definido")
    End Sub

    <TestMethod>
    Public Sub Seccion_Cdemanda_AplastamientoNoConfinado_NoEsAdmisible()
        ' φ de la base del caso C: P(c) no es monótona y el primer cruce con concreto
        ' no confinado está por encima de εcu → se rechaza (antes daba c = 3.24 m, M ≈ 0).
        Dim s = SeccionManual()
        Dim nc = s.Cdemanda(3000, 0.00664784, True, ModeloConcretoDemanda.NoConfinadoParabolico)
        Assert.IsFalse(nc.Convergio, nc.Mensaje)
        Dim pop = s.Cdemanda(3000, 0.00664784, True, ModeloConcretoDemanda.PopovicsSinConfinar)
        Assert.IsTrue(pop.Convergio)
        Assert.IsTrue(pop.EpsConcreto > 0.003 AndAlso pop.Mensaje.Contains("sobrestima"))
        ' En rango (ε < 0.003) los dos modelos coinciden de cerca.
        Dim a = s.Cdemanda(3000, 0.001622222, True, ModeloConcretoDemanda.NoConfinadoParabolico)
        Dim b = s.Cdemanda(3000, 0.001622222, True, ModeloConcretoDemanda.PopovicsSinConfinar)
        Assert.AreEqual(a.C, b.C, 0.01)
    End Sub

    <TestMethod>
    Public Sub Evaluador_Referencia_EncadenaSeccionYMetodos()
        Dim ev As New EvaluadorLabEB(ReferenciaLabEB.Muro(), ReferenciaLabEB.Seccion())
        Dim p As New ParametrosLabEB With {.DeltaObjetivo = 0.285, .FactorLpLw = 0.5, .FraccionPlastica = 0.65}
        Dim a = ev.Evaluar(New MetodoA_NSR10(), p)
        Assert.AreEqual(1.1505, a.Metodo.Niveles(0).Indice, 0.001)
        Assert.IsTrue(a.RequiereNormativo)
        Assert.AreEqual(4.0, a.ExtensionVerticalNormativa, 0.0000001)
        Assert.AreEqual(0.4074, a.LEBh(0), 0.001)
        Dim f = ev.Evaluar(New MetodoF_Reconstruccion(), p)
        Assert.AreEqual(TipoC.Demanda, f.Metodo.Niveles(0).TipoC)
        Assert.AreEqual(1.709, f.Metodo.Niveles(0).Indice, 0.005, "Cdem/Clim,φ = εc/εlim")
        Assert.AreEqual(f.SeccionDem(0).EpsConcreto / 0.003, f.Metodo.Niveles(0).Indice, 0.001)
        Assert.IsTrue(f.Normativo.Niveles(0).Estado = EstadoEval.Excede, "el normativo viaja siempre aparte")
        Dim e = ev.Evaluar(New MetodoE_CurvaturaRotaciones(), p)
        Assert.IsTrue(e.Metodo.Niveles.All(Function(x) x.Estado = EstadoEval.NoEvaluable), "sin rotaciones no se inventa nada")
    End Sub

    <TestMethod>
    Public Sub Evaluador_AplastamientoNoConfinado_SeMarcaExcede()
        Dim ev As New EvaluadorLabEB(ReferenciaLabEB.Muro(), ReferenciaLabEB.Seccion()) With {.Modelo = ModeloConcretoDemanda.NoConfinadoParabolico}
        Dim f = ev.Evaluar(New MetodoF_Reconstruccion(), New ParametrosLabEB With {.DeltaObjetivo = 0.285})
        Dim b = f.Metodo.Niveles(0)
        Assert.AreEqual(EstadoEval.Excede, b.Estado)
        Assert.IsTrue(Double.IsPositiveInfinity(b.Indice))
        Assert.IsFalse(b.Advertencias.Any(Function(x) x.Contains("aproximado")), "no cae en silencio al Cnom")
    End Sub

    <TestMethod>
    Public Sub Detallado_ExtensionVertical()
        Dim aviso As String = ""
        Assert.AreEqual(4.0, DetalladoEBLab.ExtensionVertical(4.0, 8000, 1000, aviso), 0.0000001)
        Assert.AreEqual(5.0, DetalladoEBLab.ExtensionVertical(4.0, 20000, 1000, aviso), 0.0000001)
        Assert.AreEqual(4.0, DetalladoEBLab.ExtensionVertical(4.0, 20000, 0, aviso), 0.0000001)
        Assert.AreNotEqual("", aviso)
    End Sub

    <TestMethod>
    Public Sub EvaluarTodos_SeisMetodos_IgualQueUnoAUno()
        Dim ev As New EvaluadorLabEB(ReferenciaLabEB.Muro(), ReferenciaLabEB.Seccion())
        Dim p As New ParametrosLabEB With {.DeltaObjetivo = 0.285}
        Dim todos = ev.EvaluarTodos(p)
        CollectionAssert.AreEqual({"A", "B", "C", "D", "E", "F"}, todos.Keys.ToArray())
        For Each m In CatalogoMetodosEB.Todos()
            Dim uno = ev.Evaluar(m, p)
            For i = 0 To uno.Metodo.Niveles.Count - 1
                Dim a = uno.Metodo.Niveles(i).Indice, b = todos(m.Id).Metodo.Niveles(i).Indice
                Assert.IsTrue((Double.IsNaN(a) AndAlso Double.IsNaN(b)) OrElse a = b, $"{m.Id} nivel {i}")
            Next
        Next
    End Sub

    <TestMethod>
    Public Sub Lectura_Referencia_SeparaNormativoYNoReduce()
        Dim ev As New EvaluadorLabEB(ReferenciaLabEB.Muro(), ReferenciaLabEB.Seccion())
        Dim p As New ParametrosLabEB With {.DeltaObjetivo = 0.285}
        Dim L = LecturaLabEB.Generar(ev.EvaluarTodos(p), p)
        StringAssert.StartsWith(L(0), "NSR-10 (A): C/Clim = 1.15")
        StringAssert.Contains(L(0), "REQUIERE")
        StringAssert.Contains(L(0), "LEB,h ≥ 0.41 m")
        StringAssert.Contains(L(1), "exceden: A, B, F")
        StringAssert.Contains(L(1), "sin datos: E")
        Assert.IsTrue(L.Any(Function(x) x.StartsWith("F (") AndAlso x.Contains("más exigente que la norma")))
        StringAssert.StartsWith(L.Last(), "Los métodos B a F son de estudio")
        Assert.IsFalse(L.Any(Function(x) x.ToLower().Contains("reducir")), "nunca propone reducir el requisito normativo")
    End Sub

    <TestMethod>
    Public Sub Lectura_DesplazamientoPequeno_NoRequiere()
        Dim muro = ReferenciaLabEB.Muro()
        Dim k = 0.02 / ReferenciaLabEB.Desplazamientos.Last()
        For i = 0 To muro.Niveles.Count - 1 : muro.Niveles(i).U = ReferenciaLabEB.Desplazamientos(i) * k : Next
        Dim ev As New EvaluadorLabEB(muro, ReferenciaLabEB.Seccion())
        Dim p As New ParametrosLabEB With {.DeltaObjetivo = 0.02}
        Dim todos = ev.EvaluarTodos(p)
        Dim L = LecturaLabEB.Generar(todos, p)
        Assert.IsFalse(todos("A").RequiereNormativo)
        StringAssert.Contains(L(0), "no requiere elemento de borde")
        StringAssert.Contains(L(0), "criterio de esfuerzos")
    End Sub

End Class
