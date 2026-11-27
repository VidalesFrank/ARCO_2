Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports System.Collections.Generic
Imports ARCO
Imports ARCO.eNumeradores

''' <summary>
''' Elementos de borde de muros, criterio por deformaciones (NSR-10 C.21.9.6.2).
'''
''' c tiene que ser "consistente con el desplazamiento de diseño δu": un muro en
''' X se revisa con las combinaciones de sismo X principal (OrtX = 1.0·Sx + 0.3·Sy)
''' y uno en Y con las de sismo Y. Hasta 2026-11-27 c se tomaba sobre TODAS las
''' combinaciones de diseño, y como c solo depende de Pu gobernaba la de mayor
''' compresión (1.4CM o el sismo ortogonal). Además P se guardaba en valor
''' absoluto: una tracción por volcamiento entraba como compresión.
''' Los nombres de los casos vienen del modelo real 58501_INK_V01.e2k.
''' </summary>
<TestClass>
Public Class MuroCombinacionesCTests

    ' ── Clasificación por nombre ─────────────────────────────────────────

    <TestMethod>
    Public Sub Clasifica_ConvencionOrtDeLaEmpresa()
        Assert.AreEqual(MuroCombinacionesCService.eSismoPrincipal.X,
            MuroCombinacionesCService.ClasificarCombinacion("(27_d) 1.2CM+1.0OrtX+1.0CV+1.6H"))
        Assert.AreEqual(MuroCombinacionesCService.eSismoPrincipal.Y,
            MuroCombinacionesCService.ClasificarCombinacion("(28_d) 1.2CM+1.0OrtY+1.0CV+1.6H"))
        Assert.AreEqual(MuroCombinacionesCService.eSismoPrincipal.X,
            MuroCombinacionesCService.ClasificarCombinacion("(41_d) 0.9CM+2.0OrtX"))
        Assert.AreEqual(MuroCombinacionesCService.eSismoPrincipal.Y,
            MuroCombinacionesCService.ClasificarCombinacion("(11_d) CM+0.525OrtY+0.75CV+H+G"))
    End Sub

    <TestMethod>
    Public Sub Clasifica_SismoExplicitoPorCoeficiente()
        Assert.AreEqual(MuroCombinacionesCService.eSismoPrincipal.X,
            MuroCombinacionesCService.ClasificarCombinacion("1.2CM+1.0CV+1.0SismoX+0.3SismoY"))
        Assert.AreEqual(MuroCombinacionesCService.eSismoPrincipal.Y,
            MuroCombinacionesCService.ClasificarCombinacion("1.2CM+1.0CV+0.3SismoX+1.0SismoY"))
        Assert.AreEqual(MuroCombinacionesCService.eSismoPrincipal.Y,
            MuroCombinacionesCService.ClasificarCombinacion("0.9CM-0.3Sx-1.0Sy"))
        Assert.AreEqual(MuroCombinacionesCService.eSismoPrincipal.X,
            MuroCombinacionesCService.ClasificarCombinacion("1.2D+L+EQX"))
    End Sub

    <TestMethod>
    Public Sub Clasifica_SufijoMaxMinNoCambiaLaDireccion()
        Assert.AreEqual(MuroCombinacionesCService.eSismoPrincipal.X,
            MuroCombinacionesCService.ClasificarCombinacion("(31_d) 0.9CM+1.0OrtX+1.6H (Max)"))
        Assert.AreEqual(MuroCombinacionesCService.eSismoPrincipal.Y,
            MuroCombinacionesCService.ClasificarCombinacion("(32_d) 0.9CM+1.0OrtY+1.6H Min"))
    End Sub

    <TestMethod>
    Public Sub Clasifica_GravedadVientoYEnvolventeNoSonSismo()
        For Each n In {"(20_d) 1.4CM", "(21_d) 1.2CM+1.6CV+1.6H+0.5G",
                       "(25_d) 1.2CM+1.0Wx+1.0CV+1.6H", "(30_d) 0.9CM+1.0Wy+1.6H",
                       "(60_d) EnvolventeDiseño", ""}
            Assert.AreEqual(MuroCombinacionesCService.eSismoPrincipal.Ninguno,
                MuroCombinacionesCService.ClasificarCombinacion(n), n)
        Next
    End Sub

    <TestMethod>
    Public Sub Clasifica_EmpateXYEsAmbiguoYNoSePropone()
        Assert.AreEqual(MuroCombinacionesCService.eSismoPrincipal.Ambiguo,
            MuroCombinacionesCService.ClasificarCombinacion("1.2CM+1.0Sx+1.0Sy"))
        Dim prop = MuroCombinacionesCService.ProponerCombinacionesC({"1.2CM+1.0Sx+1.0Sy"}, eDireccion.X)
        Assert.AreEqual(0, prop.Count)
    End Sub

    ' ── Dirección del muro ───────────────────────────────────────────────

    <TestMethod>
    Public Sub Direccion_PorAnguloNoPorUmbralDe10Grados()
        Assert.AreEqual(eDireccion.X, MuroCombinacionesCService.DireccionPorAngulo(0))
        Assert.AreEqual(eDireccion.Y, MuroCombinacionesCService.DireccionPorAngulo(90))
        Assert.AreEqual(eDireccion.X, MuroCombinacionesCService.DireccionPorAngulo(180), "180° es X; antes salía Y")
        Assert.AreEqual(eDireccion.Y, MuroCombinacionesCService.DireccionPorAngulo(270))
        Assert.AreEqual(eDireccion.X, MuroCombinacionesCService.DireccionPorAngulo(359.5))
        Assert.AreEqual(eDireccion.X, MuroCombinacionesCService.DireccionPorAngulo(30))
        Assert.AreEqual(eDireccion.Y, MuroCombinacionesCService.DireccionPorAngulo(60))
    End Sub

    ' ── c por dirección ──────────────────────────────────────────────────

    Private Const C_GRAV As String = "(20_d) 1.4CM"
    Private Const C_X As String = "(27_d) 1.2CM+1.0OrtX+1.0CV+1.6H"
    Private Const C_Y As String = "(28_d) 1.2CM+1.0OrtY+1.0CV+1.6H"

    ' Muro 0.20 × 3.00 m, f'c 28, #5 cada 0.20 m en dos capas.
    Private Shared Function Seccion(dir As eDireccion) As SeccionMuro
        Dim s As New SeccionMuro With {
            .Piso = "P1", .tw_Planos = 0.2F, .Lw_Planos = 3.0F, .fc = 28, .fy = 420,
            .Direccion_Muro = dir
        }
        Dim y As Single = -1.45F
        While y <= 1.45F + 0.0001F
            s.ListaRefuerzoCompleto_Bot.Add(New RefuerzoSimple(1, "#5", 15.9F, 199.7F, -0.06F, y))
            s.ListaRefuerzoCompleto_Bot.Add(New RefuerzoSimple(1, "#5", 15.9F, 199.7F, 0.06F, y))
            y += 0.2F
        End While
        ' P con signo (compresión > 0). 1.4CM tiene la MAYOR compresión y el
        ' sismo Y más compresión que el X: si no se filtrara, ninguno de los
        ' dos sismos gobernaría un muro en X.
        s.Lista_Combinaciones.Add(Fuerza(C_GRAV, 5000, 10))
        s.Lista_Combinaciones.Add(Fuerza(C_X, 2000, 3000))
        s.Lista_Combinaciones.Add(Fuerza(C_Y, 4000, 500))
        Return s
    End Function

    Private Shared Function Fuerza(nombre As String, p As Single, m As Single) As SeccionMuro.Fuerzas_Elementos
        Return New SeccionMuro.Fuerzas_Elementos With {
            .Name = nombre, .P = Math.Abs(p), .M3 = Math.Abs(m), .V2 = 100,
            .P_Top = p, .P_Bot = p, .M3_Top = m, .M3_Bot = m, .V2_Top = 100, .V2_Bot = 100,
            .TieneFuerzasConSigno = True, .P_ConSigno = True
        }
    End Function

    Private Shared Function Muros() As cMuros
        Dim m As New cMuros()
        m.ListA_Combinaciones_Design.AddRange({C_GRAV, C_X, C_Y})
        Return m
    End Function

    <TestMethod>
    Public Sub MuroEnX_CGobernadoPorSismoX_NoPorGravedadNiSismoY()
        Dim sec = Seccion(eDireccion.X)
        Dim cTop As MuroCService.ResultadoC = Nothing, cBot As MuroCService.ResultadoC = Nothing
        Assert.IsTrue(MuroCService.CalcularC_SeccionPorDireccion(sec, Muros(), cTop, cBot))
        Assert.AreEqual(C_X, cBot.Combo_Gobernante)
        Assert.AreEqual(2000.0F, cBot.Pu_Gob, 0.1F)
    End Sub

    <TestMethod>
    Public Sub MuroEnY_CGobernadoPorSismoY()
        Dim sec = Seccion(eDireccion.Y)
        Dim cTop As MuroCService.ResultadoC = Nothing, cBot As MuroCService.ResultadoC = Nothing
        Assert.IsTrue(MuroCService.CalcularC_SeccionPorDireccion(sec, Muros(), cTop, cBot))
        Assert.AreEqual(C_Y, cBot.Combo_Gobernante)
    End Sub

    <TestMethod>
    Public Sub FiltrarPorDireccion_DaMenorCQueTodasLasCombinaciones()
        ' El comportamiento anterior (todas) toma 1.4CM con P = 5000.
        Dim sec = Seccion(eDireccion.X)
        Dim cTodas = MuroCService.CalcularC_UnLado(sec, Muros().ListA_Combinaciones_Design,
                                                    sec.ListaRefuerzoCompleto_Bot, esTop:=False)
        Dim cTop As MuroCService.ResultadoC = Nothing, cBot As MuroCService.ResultadoC = Nothing
        MuroCService.CalcularC_SeccionPorDireccion(sec, Muros(), cTop, cBot)
        Assert.AreEqual(C_GRAV, cTodas.Combo_Gobernante)
        Assert.IsTrue(cBot.C_Max < cTodas.C_Max)
    End Sub

    <TestMethod>
    Public Sub SinCombinacionesEnLaDireccion_NoCaeATodas()
        ' Una lista vacía en DetalleCombinaciones significa "todas"; el
        ' resolvedor por dirección no debe caer ahí.
        Dim m As New cMuros()
        m.ListA_Combinaciones_Design.AddRange({C_GRAV, C_Y})
        Dim cTop As MuroCService.ResultadoC = Nothing, cBot As MuroCService.ResultadoC = Nothing
        Assert.IsFalse(MuroCService.CalcularC_SeccionPorDireccion(Seccion(eDireccion.X), m, cTop, cBot))
        Assert.IsNull(cBot)
    End Sub

    <TestMethod>
    Public Sub Traccion_DaMenorCQueLaMismaCompresion()
        Dim sec = Seccion(eDireccion.X)
        sec.Lista_Combinaciones.Clear()
        sec.Lista_Combinaciones.Add(Fuerza(C_X, -1500, 3000))
        Dim cTrac = MuroCService.CalcularC_UnLado(sec, {C_X}.ToList(), sec.ListaRefuerzoCompleto_Bot, esTop:=False)
        sec.Lista_Combinaciones.Clear()
        sec.Lista_Combinaciones.Add(Fuerza(C_X, 1500, 3000))
        Dim cComp = MuroCService.CalcularC_UnLado(sec, {C_X}.ToList(), sec.ListaRefuerzoCompleto_Bot, esTop:=False)
        Assert.IsTrue(cTrac.C_Max > 0)
        Assert.IsTrue(cTrac.C_Max < cComp.C_Max, $"tracción {cTrac.C_Max} vs compresión {cComp.C_Max}")
    End Sub

    ' ── Signos: de ETABS (compresión < 0) a ARCO (compresión > 0) ─────────

    <TestMethod>
    Public Sub Signo_ETABSCompresionNegativa_ARCOCompresionPositiva()
        Assert.AreEqual(3000.0F, MuroCService.PDesdeETABS(-3000))   ' compresión
        Assert.AreEqual(-3000.0F, MuroCService.PDesdeETABS(3000))   ' tracción
    End Sub

    ' Fuerza tal como la arma la importación a partir del P crudo de ETABS.
    Private Shared Function FuerzaDesdeETABS(nombre As String, pEtabs As Single, m As Single) As SeccionMuro.Fuerzas_Elementos
        Return Fuerza(nombre, MuroCService.PDesdeETABS(pEtabs), m)
    End Function

    <TestMethod>
    Public Sub Signo_CompresionDeETABS_DaSigmaPositivaYMayorC()
        ' Muro 0.20 × 3.00: A = 0.6 m², S = t·L²/6 = 0.3 m³.
        ' ETABS P = −3000 (compresión), M = 1000:
        '   σ = 3000/0.6 + 1000/0.3 = 5000 + 3333 = 8333 kN/m² = 8.33 MPa (compresión)
        Dim sec = Seccion(eDireccion.X)
        sec.Lista_Combinaciones.Clear()
        sec.Lista_Combinaciones.Add(FuerzaDesdeETABS(C_X, -3000, 1000))
        Dim dComp = MuroCService.DetalleCombinaciones_UnLado(sec, {C_X}.ToList(), sec.ListaRefuerzoCompleto_Bot, esTop:=False).Single()
        Assert.AreEqual(3000.0F, dComp.Pu, 0.1F, "Pu de compresión debe entrar positivo")
        Assert.AreEqual(8.333F, dComp.Sigma_D, 0.01F)

        ' ETABS P = +2400 (tracción; la sección resiste fy·As ≈ 2516 kN a
        ' tracción pura): σ = −4000 + 3333 = −0.67 MPa → el borde queda en
        ' tracción y no puede pedir EB por esfuerzos.
        sec.Lista_Combinaciones.Clear()
        sec.Lista_Combinaciones.Add(FuerzaDesdeETABS(C_X, 2400, 1000))
        Dim dTrac = MuroCService.DetalleCombinaciones_UnLado(sec, {C_X}.ToList(), sec.ListaRefuerzoCompleto_Bot, esTop:=False).Single()
        Assert.AreEqual(-2400.0F, dTrac.Pu, 0.1F, "Pu de tracción debe entrar negativo")
        Assert.AreEqual(-0.667F, dTrac.Sigma_D, 0.01F)

        Assert.IsTrue(dComp.c > dTrac.c, $"c compresión {dComp.c} debe superar c tracción {dTrac.c}")
    End Sub

    <TestMethod>
    Public Sub Signo_EnvolventeMaxMin_TomaLaFilaDeMayorCompresion()
        ' Combinación espectral: ETABS da Max (P algebraico mayor = menos
        ' compresión) y Min (P más negativo = más compresión). Pu debe salir
        ' de la fila Min de ETABS.
        Dim sec = Seccion(eDireccion.X)
        sec.Lista_Combinaciones.Clear()
        sec.Lista_Combinaciones.Add(FuerzaDesdeETABS(C_X & " Max", -800, 2500))
        sec.Lista_Combinaciones.Add(FuerzaDesdeETABS(C_X & " Min", -2600, -2500))
        Dim d = MuroCService.DetalleCombinaciones_UnLado(sec,
                    {C_X & " Max", C_X & " Min"}.ToList(), sec.ListaRefuerzoCompleto_Bot, esTop:=False).Single()
        Assert.AreEqual(2600.0F, d.Pu, 0.1F)
    End Sub

    ' ── Validación del usuario ───────────────────────────────────────────

    <TestMethod>
    Public Sub ValidadasPorElUsuario_MandanSobreLaPropuesta()
        Dim m = Muros()
        m.Lista_Combinaciones_C_X.Add(C_GRAV)        ' decisión del usuario
        m.Combinaciones_C_Validadas = True
        CollectionAssert.AreEqual({C_GRAV}, m.CombinacionesC(eDireccion.X).ToArray())
        Assert.AreEqual(0, m.CombinacionesC(eDireccion.Y).Count)
    End Sub

    <TestMethod>
    Public Sub Validadas_SoloLasQueSiguenSiendoDeDiseno()
        Dim m = Muros()
        m.Lista_Combinaciones_C_X.AddRange({C_X, "(99_d) ya no existe"})
        m.Combinaciones_C_Validadas = True
        CollectionAssert.AreEqual({C_X}, m.CombinacionesC(eDireccion.X).ToArray())
    End Sub

    <TestMethod>
    Public Sub Reiniciar_VuelveALaPropuestaAutomatica()
        Dim m = Muros()
        m.Lista_Combinaciones_C_X.Add(C_GRAV)
        m.Combinaciones_C_Validadas = True
        m.ReiniciarCombinacionesC()
        CollectionAssert.AreEqual({C_X}, m.CombinacionesC(eDireccion.X).ToArray())
        CollectionAssert.AreEqual({C_Y}, m.CombinacionesC(eDireccion.Y).ToArray())
    End Sub

    ' ── Auditoría coherente con el veredicto ─────────────────────────────

    <TestMethod>
    Public Sub Auditoria_MuestraTodasPeroGobiernaLaDeLaDireccion()
        Dim sec = Seccion(eDireccion.X)
        Dim det = MuroCService.DetalleAuditoria(sec, Muros(), sec.ListaRefuerzoCompleto_Bot, esTop:=False)
        Assert.AreEqual(3, det.Count, "σ se revisa con todas las combinaciones")
        Dim gob = det.Single(Function(d) d.EsGobernanteC)
        Assert.AreEqual(C_X, gob.Combo)
        Assert.IsFalse(det.Single(Function(d) d.Combo = C_GRAV).EntraEnC)
        Assert.IsFalse(det.Single(Function(d) d.Combo = C_Y).EntraEnC)
    End Sub

    ' ── Esfuerzos y límites ──────────────────────────────────────────────

    <TestMethod>
    Public Sub SigmaChequeo_SinCalculoDeARCO_CaeAETABS()
        Dim s As New SeccionMuro With {.Esf_I_Bot = 7.5F, .Esf_I_Bot_ARCO = 3.0F, .Combo_Esf_Bot = ""}
        Assert.AreEqual(7.5F, MuroCService.SigmaChequeo(s, True, False, usarARCO:=True))
        s.Combo_Esf_Bot = C_X
        Assert.AreEqual(3.0F, MuroCService.SigmaChequeo(s, True, False, usarARCO:=True))
        Assert.AreEqual(7.5F, MuroCService.SigmaChequeo(s, True, False, usarARCO:=False))
    End Sub

    <TestMethod>
    Public Sub CLim_DeltaSobreHwMinimo0007_DES_Y_00035_DMO()
        ' δu/hw = 0.01/30 ≈ 0.0003 → manda el mínimo.
        Assert.AreEqual(3.0 / (600 * 0.007), CDbl(MuroService.EB_C(eDisipasion.DES, 0.01F, 30, 3)), 0.0005)
        Assert.AreEqual(3.0 / (600 * 0.0035), CDbl(MuroService.EB_C(eDisipasion.DMO, 0.01F, 30, 3)), 0.0005)
    End Sub

End Class
