Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports System.IO
Imports System.Linq
Imports System.Runtime.Serialization.Formatters.Binary
Imports ARCO

''' <summary>
''' Dado combinado: varios apoyos de ETABS sobre un mismo dado (2026-12-14).
''' Caso base: dado 5.0 × 1.5 m, columnas a x' = −1.5 (principal) y +1.5
''' (agrupada), dos pilotes centrales en x' = ±0.5. Sin peso propio.
''' </summary>
<TestClass>
Public Class DadoCombinadoTests

    Private Shared Function Caso(fzPrincipal As Double, fzAgrupado As Double,
                                 Optional anguloDado As Double = 0) As cPilotes
        Dim c As New cPilotes()
        c.UsarPesoEstabilizante = False
        c.TiposPilote.Add(New TipoPilote With {
            .Nombre = "PP60", .Tipo = eTipoPilote.Perforado,
            .Diametro = 0.6, .Longitud = 15, .Qc_Admisible = 3000, .Qt_Admisible = 800,
            .Fc = 21, .Fy = 420, .NumBarras_Long = 6, .Diametro_Barra_Long = "#5"})
        Dim td As New TipoDado With {
            .Nombre = "DC", .Espesor = 0.8, .Recubrimiento = 0.075,
            .Fc = 28, .Fy = 420, .LadoColumna_X = 0.4, .LadoColumna_Y = 0.4, .Beta_Puntal = 0.75,
            .ColumnaX = -1.5, .ColumnaY = 0}
        td.Pilotes.Add(New PilotePosicion(-0.5, 0, "PP60"))
        td.Pilotes.Add(New PilotePosicion(0.5, 0, "PP60"))
        td.Poligono = PiloteService.GenerarPoligonoRectangular(5.0, 1.5)
        c.TiposDado.Add(td)

        ' Segundo apoyo a 3 m del principal, sobre el eje x' del dado.
        Dim rad = anguloDado * Math.PI / 180
        Dim d1 As New Dado With {.JointLabel = "J1", .NombreTipoDado = "DC", .X_Global = 10, .Y_Global = 20,
                                 .AnguloPlanta = anguloDado}
        d1.Combinaciones.Add(New CombinacionDado With {.LoadCase = "U1", .FZ = fzPrincipal})
        Dim d2 As New Dado With {.JointLabel = "J2", .NombreTipoDado = "D_PREVIO",
                                 .X_Global = 10 + 3 * Math.Cos(rad), .Y_Global = 20 + 3 * Math.Sin(rad)}
        d2.Combinaciones.Add(New CombinacionDado With {.LoadCase = "U1", .FZ = fzAgrupado})
        c.Dados.Add(d1)
        c.Dados.Add(d2)
        DadoCombinadoService.Agrupar(c, d1, {d2})
        Return c
    End Function

    Private Shared Function Resultado(c As cPilotes) As PiloteService.ResultadoDado
        Return PiloteService.EvaluarDado(c.Dados(0), c.TiposDado(0), c.TiposPilote(0), c)
    End Function

    ' ─── Agrupar / desagrupar ───────────────────────────────────────

    <TestMethod>
    Public Sub Agrupar_QuitaElApoyoDeLaLista_YDesagruparLoDevuelve()
        Dim c = Caso(1000, 1000)
        Assert.AreEqual(1, c.Dados.Count)
        Assert.IsTrue(c.Dados(0).EsCombinado())
        Assert.AreEqual("J1 + J2", c.Dados(0).EtiquetaApoyos())

        Dim nuevos = DadoCombinadoService.Desagrupar(c, c.Dados(0))
        Assert.AreEqual(2, c.Dados.Count)
        Assert.AreEqual(1, nuevos.Count)
        Assert.AreEqual("J2", nuevos(0).JointLabel)
        Assert.AreEqual("D_PREVIO", nuevos(0).NombreTipoDado, "Recupera el tipo de dado que tenía.")
        Assert.AreEqual(1000, nuevos(0).Combinaciones.Single().FZ, 1.0E-9)
        Assert.IsFalse(c.Dados(0).EsCombinado())
    End Sub

    <TestMethod>
    Public Sub PosicionLocal_RespetaElGiroDelDado()
        For Each ang In {0.0, 90.0, 37.0, -120.0}
            Dim c = Caso(1000, 1000, ang)
            Dim pts = DadoCombinadoService.PuntosDeCarga(c.Dados(0), c.TiposDado(0))
            Assert.AreEqual(2, pts.Count)
            Assert.AreEqual(1.5, pts(1).X, 1.0E-9, $"θ = {ang}: el apoyo agrupado cae en x' = +1.5")
            Assert.AreEqual(0.0, pts(1).Y, 1.0E-9)
        Next
    End Sub

    ' ─── Reparto a pilotes ──────────────────────────────────────────

    <TestMethod>
    Public Sub CargasIguales_SeSumanYRepartenPorIgual()
        Dim c = Caso(1000, 1000)
        Dim f = PiloteService.FuerzasPilotesCombinacion(c.Dados(0), c.TiposDado(0), c.Dados(0).Combinaciones(0))
        Assert.AreEqual(1000, f(0), 1.0E-6)
        Assert.AreEqual(1000, f(1), 1.0E-6)
    End Sub

    <TestMethod>
    Public Sub CargasDistintas_GeneranPe_ConEquilibrio()
        ' P = 2000; M_y = 1500·(−1.5) + 500·(+1.5) = −1500 kN·m; Σx² = 0.5
        ' → F = 1000 ∓ 1500·0.5/0.5 = 2500 (izq) y −500 (der)
        Dim c = Caso(1500, 500)
        Dim f = PiloteService.FuerzasPilotesCombinacion(c.Dados(0), c.TiposDado(0), c.Dados(0).Combinaciones(0))
        Assert.AreEqual(2500, f(0), 1.0E-6)
        Assert.AreEqual(-500, f(1), 1.0E-6)
        Assert.AreEqual(2000, f.Sum(), 1.0E-6)
    End Sub

    <TestMethod>
    Public Sub CargasDistintas_DadoGirado_MismoReparto()
        Dim c = Caso(1500, 500, 63)
        Dim f = PiloteService.FuerzasPilotesCombinacion(c.Dados(0), c.TiposDado(0), c.Dados(0).Combinaciones(0))
        Assert.AreEqual(2500, f(0), 1.0E-6, "La posición del agrupado se lleva a ejes del dado.")
        Assert.AreEqual(-500, f(1), 1.0E-6)
    End Sub

    <TestMethod>
    Public Sub ComboSoloEnElAgrupado_SeEvalua()
        ' Antes se recorrían solo las combinaciones del apoyo principal.
        Dim c = Caso(1000, 1000)
        c.Dados(0).ApoyosAgrupados(0).Combinaciones.Add(New CombinacionDado With {.LoadCase = "SOLO_J2", .FZ = 800})
        Dim r = Resultado(c)
        Dim rc = r.PorCombinacion.SingleOrDefault(Function(x) x.LoadCase = "SOLO_J2")
        Assert.IsNotNull(rc, "La combinación del agrupado entra al cálculo.")
        Assert.AreEqual(800, rc.Fuerzas.Sum(), 1.0E-6)
    End Sub

    <TestMethod>
    Public Sub Lateral_SumaLosApoyos()
        Dim c = Caso(1000, 1000)
        c.Dados(0).Combinaciones(0).VX = 100
        c.Dados(0).ApoyosAgrupados(0).Combinaciones(0).VX = 140
        c.Dados(0).ApoyosAgrupados(0).Combinaciones(0).VY = 70
        Dim r = Resultado(c)
        ' V = √(240² + 70²) = 250 kN / 2 pilotes
        Assert.AreEqual(125, r.Vu_Pilote_Max, 1.0E-9)
    End Sub

    <TestMethod>
    Public Sub MomentoResidual_SumaLosMomentosDeTodasLasColumnas()
        Dim c = Caso(1000, 1000)
        Dim d = c.Dados(0), td = c.TiposDado(0)
        d.Combinaciones(0).MX = 100
        d.ApoyosAgrupados(0).Combinaciones(0).MX = 60
        d.Beta_M = 0.5
        d.Combo_Gob_Compresion = "U1"
        Dim f = DadoChequeosService.EvaluarFlexoPilotes(d, td, Resultado(c), c)
        Assert.AreEqual(0.5 * 160 / 2, f.M_X_Pilote, 1.0E-9, "Antes solo tomaba el MX del principal.")
    End Sub

    ' ─── Viga entre columnas ────────────────────────────────────────

    <TestMethod>
    Public Sub Viga_MomentoNegativoEntreColumnas_EsElDeLaEstatica()
        ' Pilotes de 1000 en ±0.5, columnas de 1000 en ±1.5. En x' = 0:
        ' M = 1000·0.5 − 1000·1.5 = −1000 kN·m (tracción arriba).
        Dim c = Caso(1000, 1000)
        Dim v = DadoCombinadoService.EvaluarVigaCombinada(c.Dados(0), c.TiposDado(0), Resultado(c), c)
        Assert.AreEqual(1000, v.Mu_Neg, 1.0E-6)
        Assert.AreEqual(0, v.Mu_Pos, 1.0E-6, "No hay tracción abajo en este caso.")
        Assert.AreEqual(3.0, v.Longitud, 1.0E-9)
        Assert.AreEqual(1.5, v.Ancho_b, 1.0E-9)
        Assert.AreEqual("X", v.DireccionBarras)
        ' As = 1000e6 / (0.9·420·0.9·725) / 100 = 40.54 cm²
        Assert.AreEqual(1000000000.0 / (0.9 * 420 * 0.9 * 725) / 100, v.As_Req_Sup_cm2, 1.0E-6)
    End Sub

    <TestMethod>
    Public Sub Viga_CortanteAdDeLaCara()
        ' A d = 0.725 de la cara interior (x' = −1.3 + 0.725 = −0.575, antes del
        ' pilote en −0.5): V = −1000 → |Vu| = 1000 kN.
        Dim c = Caso(1000, 1000)
        Dim v = DadoCombinadoService.EvaluarVigaCombinada(c.Dados(0), c.TiposDado(0), Resultado(c), c)
        Assert.AreEqual(1000, v.Vu, 1.0E-6)
        Dim phiVc = 0.75 * 0.17 * Math.Sqrt(28) * 1.5 * 0.725 * 1000
        Assert.AreEqual(phiVc, v.PhiVc_kN, 1.0E-6)
        Assert.AreEqual(Math.Round(phiVc / 1000, 2), v.CD_Cortante, 1.0E-9)
    End Sub

    <TestMethod>
    Public Sub Viga_ColumnasMasCercaQueD_SinSeccionDeCortanteDentroDeLaOtraColumna()
        ' Columnas a 0.9 m: la sección a d = 0.725 de una cara (s = 0.925 y
        ' s = −0.025) cae dentro de la otra columna y no cuenta. Antes daba
        ' Vu = reacción del pilote exterior.
        Dim c = Caso(1500, 500)
        Dim d = c.Dados(0)
        d.ModoInsercion = eInsercionDado.SegunTipo     ' geometría fija del caso
        d.ApoyosAgrupados(0).X_Global = d.X_Global + 0.9
        c.TiposDado(0).Pilotes(0).X_Local = -2.1
        c.TiposDado(0).Pilotes(1).X_Local = -1.05
        Dim v = DadoCombinadoService.EvaluarVigaCombinada(d, c.TiposDado(0), Resultado(c), c)
        Assert.AreEqual(0, v.Vu, 1.0E-6)
        Assert.AreEqual(0, v.CD_Cortante, 1.0E-9)
    End Sub

    <TestMethod>
    Public Sub Viga_SinAceroSuperior_CDMinimo()
        Dim c = Caso(1000, 1000)
        c.TiposDado(0).NumBarras_Sup_X = 0
        Dim v = DadoCombinadoService.EvaluarVigaCombinada(c.Dados(0), c.TiposDado(0), Resultado(c), c)
        Assert.AreEqual(0.01, v.CD_Flexion, 1.0E-9, "Momento negativo sin acero superior no cumple.")
    End Sub

    <TestMethod>
    Public Sub Viga_ComboQueFaltaEnUnApoyo_SeAvisa()
        Dim c = Caso(1000, 1000)
        c.Dados(0).Combinaciones.Add(New CombinacionDado With {.LoadCase = "SOLO_J1", .FZ = 800})
        Dim v = DadoCombinadoService.EvaluarVigaCombinada(c.Dados(0), c.TiposDado(0), Resultado(c), c)
        Assert.AreEqual(1, v.CombosIncompletos)
        Assert.IsTrue(v.Advertencias.Count > 0)
    End Sub

    <TestMethod>
    Public Sub DadoSimple_NoEvaluaViga()
        Dim c = Caso(1000, 1000)
        DadoCombinadoService.Desagrupar(c, c.Dados(0))
        Dim d = c.Dados(0)
        Dim r = PiloteService.EvaluarDado(d, c.TiposDado(0), c.TiposPilote(0), c)
        Dim v = DadoCombinadoService.EvaluarVigaCombinada(d, c.TiposDado(0), r, c)
        Assert.AreEqual(0, v.CD_Flexion)
        Assert.AreEqual(0, v.CD_Cortante)
    End Sub

    ' ─── Punzonamiento y STM por columna ────────────────────────────

    <TestMethod>
    Public Sub Tributario_CadaPiloteASuColumnaMasCercana()
        Dim c = Caso(1000, 1000)
        Dim pts = DadoCombinadoService.PuntosDeCarga(c.Dados(0), c.TiposDado(0))
        Dim trib = DadoCombinadoService.TributarioPorPilote(pts, Resultado(c).PorPilote)
        CollectionAssert.AreEqual({0, 1}, trib)
    End Sub

    <TestMethod>
    Public Sub Punzonamiento_PorColumna_IgualAlDeUnaColumnaConSuPilote()
        ' Por simetría, el C/D del combinado = el de la columna principal con
        ' solo su pilote tributario.
        Dim c = Caso(1000, 1000)
        Dim r = Resultado(c)
        Dim cd = DadoCombinadoService.CDPunzonamiento(c.Dados(0), c.TiposDado(0), r)
        Dim td = c.TiposDado(0)
        Dim cdIzq = DadoChequeosService.EvaluarPunzonamientoEnPunto(td, DadoCombinadoService.SubResultado(r, {0}),
                                                                    -1.5, 0, 0.4, 0.4).CD
        Assert.AreEqual(cdIzq, cd, 1.0E-9)
    End Sub

    <TestMethod>
    Public Sub STM_UnModeloPorColumna()
        Dim c = Caso(1000, 1000)
        Dim lista = STMService.EvaluarPorColumna(c.Dados(0), c.TiposDado(0), Resultado(c), c)
        Assert.AreEqual(2, lista.Count)
        Dim xs = lista.Select(Function(m) m.Modelo.NodoSuperior.X).OrderBy(Function(x) x).ToArray()
        Assert.AreEqual(-1.5, xs(0), 1.0E-9)
        Assert.AreEqual(1.5, xs(1), 1.0E-9)
    End Sub

    <TestMethod>
    Public Sub EvaluarTodos_LlenaLosCDDelCombinado()
        Dim c = Caso(1000, 1000)
        DadoChequeosService.EvaluarTodos(c)
        Dim d = c.Dados(0)
        Assert.IsTrue(d.CD_Flexion_Combinado > 0)
        Assert.IsTrue(d.CD_Cortante_Combinado > 0)
        Assert.IsTrue(d.CD_Punzonamiento > 0)
    End Sub

    ' ─── Posición del dado respecto a los apoyos ────────────────────

    <TestMethod>
    Public Sub Agrupar_DejaElDadoCentrado_YDesagruparVuelveAlTipo()
        Dim c = Caso(1000, 1000)
        Assert.AreEqual(eInsercionDado.CentradoEnApoyos, c.Dados(0).ModoInsercion)
        DadoCombinadoService.Desagrupar(c, c.Dados(0))
        Assert.AreEqual(eInsercionDado.SegunTipo, c.Dados(0).ModoInsercion)
    End Sub

    <TestMethod>
    Public Sub Centrado_IgnoraLaInsercionDelTipo_RepartoSimetrico()
        ' Tipo con la columna en el centro (ColumnaX = 0): según el tipo, el
        ' segundo apoyo cae en x' = 3 y todo se carga a un lado; centrado, los
        ' dos pilotes reciben lo mismo.
        Dim c = Caso(1000, 1000)
        Dim d = c.Dados(0), td = c.TiposDado(0)
        td.ColumnaX = 0
        d.ModoInsercion = eInsercionDado.SegunTipo
        Dim fTipo = PiloteService.FuerzasPilotesCombinacion(d, td, d.Combinaciones(0))
        Assert.IsTrue(Math.Abs(fTipo(0) - fTipo(1)) > 100, "Según el tipo el reparto es asimétrico.")

        d.ModoInsercion = eInsercionDado.CentradoEnApoyos
        Dim f = PiloteService.FuerzasPilotesCombinacion(d, td, d.Combinaciones(0))
        Assert.AreEqual(1000, f(0), 1.0E-6)
        Assert.AreEqual(1000, f(1), 1.0E-6)
    End Sub

    <TestMethod>
    Public Sub Centrado_DadoGirado_SigueSimetrico_YCentroCoincide()
        Dim c = Caso(1000, 1000, 63)
        Dim d = c.Dados(0), td = c.TiposDado(0)
        td.ColumnaX = 0.4 : td.ColumnaY = -0.3          ' el tipo no importa en modo centrado
        Dim f = PiloteService.FuerzasPilotesCombinacion(d, td, d.Combinaciones(0))
        Assert.AreEqual(1000, f(0), 1.0E-6)
        Assert.AreEqual(1000, f(1), 1.0E-6)
        Dim ga = DadoCombinadoService.CentroideApoyosGlobal(d)
        Dim gd = DadoCombinadoService.CentroDadoGlobal(d, td)
        Assert.AreEqual(ga.X, gd.X, 1.0E-9)
        Assert.AreEqual(ga.Y, gd.Y, 1.0E-9)
    End Sub

    <TestMethod>
    Public Sub Manual_DesplazaElDado_YApareceElPe()
        ' Centroide de pilotes 0.25 m a la derecha del de las columnas:
        ' P = 2000 con e = −0.25 → M = −500 → F = 1000 ± 500 = 1500 / 500.
        Dim c = Caso(1000, 1000)
        Dim d = c.Dados(0), td = c.TiposDado(0)
        Dim ga = DadoCombinadoService.CentroideApoyosGlobal(d)
        d.ModoInsercion = eInsercionDado.Manual
        d.CentroManual_X = ga.X + 0.25
        d.CentroManual_Y = ga.Y
        Dim f = PiloteService.FuerzasPilotesCombinacion(d, td, d.Combinaciones(0))
        Assert.AreEqual(1500, f(0), 1.0E-6)
        Assert.AreEqual(500, f(1), 1.0E-6)
        Dim gd = DadoCombinadoService.CentroDadoGlobal(d, td)
        Assert.AreEqual(ga.X + 0.25, gd.X, 1.0E-9, "El dado queda donde se pidió.")
    End Sub

    <TestMethod>
    Public Sub DadoSimple_Centrado_SinExcentricidad()
        Dim c = Caso(1000, 1000)
        DadoCombinadoService.Desagrupar(c, c.Dados(0))
        Dim d = c.Dados(0), td = c.TiposDado(0)       ' tipo con ColumnaX = −1.5
        d.ModoInsercion = eInsercionDado.CentradoEnApoyos
        Dim r = PiloteService.EvaluarDado(d, td, c.TiposPilote(0), c)
        Assert.AreEqual(0, r.Excentricidad_X, 1.0E-9)
        Assert.AreEqual(0, r.Excentricidad_Y, 1.0E-9)
    End Sub

    ' ─── Sugerencias y persistencia ─────────────────────────────────

    <TestMethod>
    Public Sub Sugerir_UneCercanos_IgnoraLejanos()
        Dim c As New cPilotes()
        c.Dados.Add(New Dado With {.JointLabel = "A", .X_Global = 0, .Y_Global = 0})
        c.Dados.Add(New Dado With {.JointLabel = "B", .X_Global = 1.2, .Y_Global = 0})
        c.Dados.Add(New Dado With {.JointLabel = "C", .X_Global = 50, .Y_Global = 0})
        Dim g = DadoCombinadoService.SugerirGrupos(c)
        Assert.AreEqual(1, g.Count)
        CollectionAssert.AreEquivalent({"A", "B"}, g(0).Select(Function(d) d.JointLabel).ToArray())
        Assert.AreEqual(3, c.Dados.Count, "Sugerir no cambia nada.")
    End Sub

    <TestMethod>
    Public Sub RoundTrip_BinaryFormatter_ConservaLosAgrupados()
        Dim c = Caso(1500, 500)
        Dim bf As New BinaryFormatter()
        Dim c2 As cPilotes
        Using ms As New MemoryStream()
            bf.Serialize(ms, c)
            ms.Position = 0
            c2 = DirectCast(bf.Deserialize(ms), cPilotes)
        End Using
        Dim d = c2.Dados.Single()
        Assert.AreEqual(1, d.ApoyosAgrupados.Count)
        Assert.AreEqual("J2", d.ApoyosAgrupados(0).JointLabel)
        Assert.AreEqual(500, d.ApoyosAgrupados(0).BuscarCombinacion("u1").FZ, 1.0E-9)
        Assert.AreEqual(13, d.ApoyosAgrupados(0).X_Global, 1.0E-9)
        Assert.AreEqual(eInsercionDado.CentradoEnApoyos, d.ModoInsercion)
    End Sub

End Class
