Imports System.Linq
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO
Imports ARCO.Funciones_00_Varias

''' <summary>
''' Diagrama de interacción de pilas (2026-11-28): PilaService.DiagramaInteraccionCircular
''' delega en DI_Circular10, y el refuerzo transversal (Condiciones del proyecto)
''' fija φc y Pn,max.
''' </summary>
<TestClass>
Public Class PilaDiagramaCircularTests

    ' Pila D = 1.0 m, 16 #8, f'c = 28 MPa, fy = 420 MPa.
    Private Const D As Single = 1.0F
    Private Const N As Integer = 16

    Private Shared Function P0() As Single
        Dim ast = N * AreaRefuerzo("#8") / 1000000.0F
        Dim ag = CSng(Math.PI * D * D / 4)
        Return (0.85F * 28 * (ag - ast) + 420 * ast) * 1000
    End Function

    Private Shared Function Diagrama(espiral As Boolean) As Single(,)
        Return PilaService.DiagramaInteraccionCircular(D, 0.075F, "#8", 0, N, 28, 200000, 0.003F, 420, espiral)
    End Function

    <TestMethod>
    Public Sub EstribosCerrados_TopeEn080P0_Phi065()
        Dim r = Diagrama(False)
        Dim p0v = P0()
        Assert.AreEqual(0.8F * p0v, r(1, 1), p0v * 0.002F, "Pn,max = 0.80·P0")
        Assert.AreEqual(0.65F * 0.8F * p0v, r(1, 3), p0v * 0.002F, "φPn,max = 0.65·0.80·P0")
        Assert.AreEqual(0.0F, r(1, 2))
    End Sub

    <TestMethod>
    Public Sub Espiral_TopeEn085P0_Phi075()
        Dim r = Diagrama(True)
        Dim p0v = P0()
        Assert.AreEqual(0.85F * p0v, r(1, 1), p0v * 0.002F, "Pn,max = 0.85·P0")
        Assert.AreEqual(0.75F * 0.85F * p0v, r(1, 3), p0v * 0.002F, "φPn,max = 0.75·0.85·P0")
    End Sub

    <TestMethod>
    Public Sub MesetaHorizontal_YMuchosPuntos()
        Dim r = Diagrama(False)
        Dim nPts = CInt(r(1, 5))
        Assert.IsTrue(nPts >= 40, $"el motor viejo daba ~10 puntos; ahora {nPts}")
        Assert.AreEqual(r(1, 3), r(2, 3), r(1, 3) * 0.001F, "meseta φ horizontal (antes diagonal desde P0)")
        Assert.IsTrue(r(2, 4) > 0, "el extremo de la meseta tiene momento")
        ' Último punto: tracción pura −fy·As con φ = 0.9
        Dim ast = N * AreaRefuerzo("#8") / 1000000.0F
        Assert.AreEqual(-420 * ast * 1000, r(nPts, 1), 1.0F)
        Assert.AreEqual(-0.9F * 420 * ast * 1000, r(nPts, 3), 1.0F)
        For k = 2 To nPts
            Assert.IsTrue(r(k, 3) <= r(k - 1, 3) + 1.0F, $"φPn sube en el punto {k}")
        Next
    End Sub

    <TestMethod>
    Public Sub Espiral_DaMasCapacidadQueEstribos_EnCompresion()
        ' Mismo P (compresión media): φMn con espiral ≥ φMn con estribos.
        Dim rE = Diagrama(False), rS = Diagrama(True)
        Dim pu = 0.3F * P0()
        Dim momE = Interpolar(rE, pu), momS = Interpolar(rS, pu)
        Assert.IsTrue(momS > momE, $"espiral {momS:F0} vs estribos {momE:F0}")
        ' En tracción controlada (P bajo) φ = 0.9 en los dos: iguales.
        Dim m0E = Interpolar(rE, 0), m0S = Interpolar(rS, 0)
        Assert.AreEqual(m0E, m0S, m0E * 0.06F)
    End Sub

    <TestMethod>
    Public Sub SinBarras_DiagramaVacio()
        Dim r = PilaService.DiagramaInteraccionCircular(D, 0.075F, "#8", 0, 0, 28, 200000, 0.003F, 420)
        Assert.AreEqual(0.0F, r(1, 5))
    End Sub

    <TestMethod>
    Public Sub CalcularDIyFlexo_UsaLaCondicionDelProyecto()
        Dim pilas As New cPilas With {.Fy = 420, .ModuloE_Acero = 200000, .Def_Uni_ConcAs = 0.003F}
        Dim p As New Elemento_Pila With {.Df = D, .N_Barra_Long = "#8", .Cant_Barras_Long = N, .fc = 28}
        p.Matriz_PU.Add(3000) : p.Matriz_MU.Add(800)
        p.Matriz_Combinaciones = New System.Collections.Generic.List(Of String) From {"U1"}

        Assert.IsTrue(PilaService.CalcularDIyFlexo(p, pilas))
        Dim fEstribos = p.Factor_Diagonal
        Assert.AreEqual(0.65F * 0.8F * P0(), p.Matriz_DI_PhiPn(0), P0() * 0.002F)

        pilas.Transversal_Circular = eNumeradores.eTransversalCircular.Espiral
        PilaService.CalcularDIyFlexo(p, pilas)
        Assert.AreEqual(0.75F * 0.85F * P0(), p.Matriz_DI_PhiPn(0), P0() * 0.002F)
        Assert.IsTrue(p.Factor_Diagonal > fEstribos, "con espiral la C/D sube")
        Assert.AreEqual("U1", p.Combinacion_Factor_Diagonal)
    End Sub

    <TestMethod>
    Public Sub CPilas_PorDefecto_EsEstribosCerrados()
        ' Un .esm viejo deserializa 0: estribos cerrados, lo que calculaba el motor anterior.
        Assert.IsFalse(New cPilas().EsEspiral)
        Assert.AreEqual(0, CInt(eNumeradores.eTransversalCircular.EstribosCerrados))
    End Sub

    <TestMethod>
    Public Sub FormCondiciones_SeInstancia()
        Using f As New Form_01_CondicionesProyecto(New cPilas())
            Assert.IsFalse(f.Cambio)
        End Using
    End Sub

    Private Shared Function Interpolar(r As Single(,), pu As Single) As Single
        Dim nPts = CInt(r(1, 5))
        For k = 1 To nPts - 1
            Dim p1 = r(k, 3), p2 = r(k + 1, 3)
            If pu <= p1 AndAlso pu >= p2 AndAlso p1 <> p2 Then
                Return r(k, 4) + (r(k + 1, 4) - r(k, 4)) * (pu - p1) / (p2 - p1)
            End If
        Next
        Return 0
    End Function

End Class
