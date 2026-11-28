Imports System.Collections.Generic
Imports System.Data
Imports System.Linq
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO
Imports ARCO.LaboratorioEB

''' <summary>
''' Desplazamientos por piso desde tablas de ETABS (E17 / E23) para el laboratorio de EB:
''' lectura por encabezado, traslado a los niveles del muro por nombre de piso, perfil relativo
''' a la base del muro y caso por defecto.
''' </summary>
<TestClass>
Public Class LaboratorioEBDesplazamientosTests

    ' Caso B del documento: u en los 11 niveles (base + 10 pisos de 3 m).
    Private Shared ReadOnly U_B As Double() = {0.0, 0.0074, 0.0294, 0.0584, 0.0888, 0.1202, 0.1523, 0.185, 0.2181, 0.2515, 0.285}
    Private Shared ReadOnly PISOS As String() = Enumerable.Range(1, 10).Select(Function(i) $"P{i}").ToArray()
    Private Shared ReadOnly H3 As Double() = Enumerable.Repeat(3.0, 10).ToArray()

    Private Shared Function Tabla(ParamArray cols As String()) As DataTable
        Dim dt As New DataTable
        For Each c In cols : dt.Columns.Add(c) : Next
        Return dt
    End Function

    ''' <summary>E23 "Story Drifts": de arriba hacia abajo, como lo exporta ETABS; valores como texto (IMEX=1).</summary>
    Private Shared Function StoryDriftsE23(Optional factor As Double = 1.0) As DataTable
        Dim dt = Tabla("Story", "Output Case", "Case Type", "Step Type", "Step Number", "Direction", "Drift", "Label", "X", "Y", "Z")
        For i = 10 To 1 Step -1
            Dim d = (U_B(i) - U_B(i - 1)) / 3.0 * factor
            dt.Rows.Add($"P{i}", "DerivaX", "LinRespSpec", "Max", "", "X", d.ToString("R", Globalization.CultureInfo.InvariantCulture), "1", "0", "0", (3 * i).ToString())
            dt.Rows.Add($"P{i}", "DerivaX", "LinRespSpec", "Max", "", "Y", (d / 10).ToString("R", Globalization.CultureInfo.InvariantCulture), "1", "0", "0", (3 * i).ToString())
            dt.Rows.Add($"P{i}", "DerivaY", "LinRespSpec", "Max", "", "X", (d / 2).ToString("R", Globalization.CultureInfo.InvariantCulture), "1", "0", "0", (3 * i).ToString())
            dt.Rows.Add($"P{i}", "Modal", "LinModal", "Mode", "1", "X", "0.5", "1", "0", "0", (3 * i).ToString())
        Next
        Return dt
    End Function

    <TestMethod>
    Public Sub StoryDriftsE23_IntegraConLasAlturasDelMuro()
        Dim t = DesplazamientosLab.Leer(StoryDriftsE23(), "Story Drifts")
        Assert.IsNotNull(t)
        Assert.AreEqual(MagnitudTablaDesplaz.DerivaEntrepiso, t.Magnitud)
        CollectionAssert.AreEqual({"DerivaX", "DerivaY"}, t.Casos("X").ToArray(), "los modales se descartan")
        Dim u = DesplazamientosLab.Perfil(t, "DerivaX", "X", PISOS, H3)
        Assert.AreEqual(11, u.Length)
        For i = 0 To 10
            Assert.AreEqual(U_B(i), u(i), 0.0000001, $"nivel {i}")
        Next
    End Sub

    <TestMethod>
    Public Sub StoryDriftsE17_CasoConMaxPegado()
        Dim dt = Tabla("Story", "Load Case/Combo", "Direction", "Drift", "Label", "X", "Y", "Z")
        For i = 10 To 1 Step -1
            dt.Rows.Add($"P{i}", "SX Max", "X", ((U_B(i) - U_B(i - 1)) / 3.0).ToString("R", Globalization.CultureInfo.InvariantCulture), "1", "0", "0", (3 * i).ToString())
        Next
        Dim t = DesplazamientosLab.Leer(dt, "Story Drifts")
        CollectionAssert.AreEqual({"SX"}, t.Casos("X").ToArray(), "' Max' es el paso, no parte del caso")
        Assert.AreEqual(0.285, DesplazamientosLab.Perfil(t, "SX", "X", PISOS, H3)(10), 0.0000001)
    End Sub

    <TestMethod>
    Public Sub DiafragmaE23_RelativoALaBaseDelMuro()
        ' Muro que arranca en P3: lo que importa es su deformación, no el movimiento de P2.
        Dim dt = Tabla("Story", "Diaphragm", "Output Case", "Case Type", "Step Type", "UX", "UY", "RZ", "Point", "X", "Y", "Z")
        For i = 10 To 1 Step -1
            dt.Rows.Add($"P{i}", "D1", "SX", "LinStatic", "", U_B(i).ToString("R", Globalization.CultureInfo.InvariantCulture), "0.001", "0", "1", "0", "0", (3 * i).ToString())
            dt.Rows.Add($"P{i}", "D1", "SX", "LinStatic", "", (-U_B(i) * 0.5).ToString("R", Globalization.CultureInfo.InvariantCulture), "0", "0", "1", "0", "0", (3 * i).ToString())
        Next
        Dim t = DesplazamientosLab.Leer(dt, "Diaphragm Center Of Mass Displacements")
        Assert.AreEqual(MagnitudTablaDesplaz.Desplazamiento, t.Magnitud)
        Dim pisosMuro = {"P3", "P4", "P5"}
        Dim u = DesplazamientosLab.Perfil(t, "SX", "X", pisosMuro, {3.0, 3.0, 3.0})
        Assert.AreEqual(0.0, u(0), 0.0000001)
        Assert.AreEqual(U_B(3) - U_B(2), u(1), 0.0000001, "u relativo al piso de abajo de la base (P2)")
        Assert.AreEqual(U_B(5) - U_B(2), u(3), 0.0000001)
        ' Un muro desde P1 (el piso más bajo de la tabla): base fija, u = U.
        Dim u1 = DesplazamientosLab.Perfil(t, "SX", "X", PISOS, H3)
        Assert.AreEqual(U_B(10), u1(10), 0.0000001)
    End Sub

    <TestMethod>
    Public Sub MaxOverAvg_UsaMaximum()
        Dim dt = Tabla("Story", "Output Case", "Case Type", "Step Type", "Direction", "Maximum", "Average", "Ratio")
        For i = 10 To 1 Step -1
            dt.Rows.Add($"P{i}", "SY", "LinStatic", "", "Y", (U_B(i) * 1.2).ToString("R", Globalization.CultureInfo.InvariantCulture), U_B(i).ToString("R", Globalization.CultureInfo.InvariantCulture), "1.2")
        Next
        Dim t = DesplazamientosLab.Leer(dt, "Story Max Over Avg Displacements")
        Assert.AreEqual(0, t.Casos("X").Count)
        Assert.AreEqual(0.285 * 1.2, DesplazamientosLab.Perfil(t, "SY", "Y", PISOS, H3)(10), 0.0000001)
    End Sub

    <TestMethod>
    Public Sub PisoFaltante_NoSeInventa()
        Dim dt = StoryDriftsE23()
        For Each r In dt.Select("Story = 'P4'") : dt.Rows.Remove(r) : Next
        Dim t = DesplazamientosLab.Leer(dt, "Story Drifts")
        Dim avisos As New List(Of String)
        Dim u = DesplazamientosLab.Perfil(t, "DerivaX", "X", PISOS, H3, avisos)
        Assert.AreEqual(U_B(3), u(3), 0.0000001)
        Assert.IsTrue(Double.IsNaN(u(4)) AndAlso Double.IsNaN(u(10)), "sin la deriva de P4 no hay u de P4 hacia arriba")
        Assert.IsTrue(avisos.Any(Function(a) a.Contains("P4")))
    End Sub

    <TestMethod>
    Public Sub TablaNoReconocida_Nothing()
        Dim dt = Tabla("Story", "Pier", "Output Case", "P", "V2")
        dt.Rows.Add("P1", "MW1", "SX", "1", "2")
        Assert.IsNull(DesplazamientosLab.Leer(dt, "Pier Forces"))
        Assert.IsNull(DesplazamientosLab.Leer(Nothing, "x"))
    End Sub

    <TestMethod>
    Public Sub CasoPorDefecto_ElDeMayorDesplazamientoEnLaCubierta()
        Dim t = DesplazamientosLab.Leer(StoryDriftsE23(), "Story Drifts")
        Assert.AreEqual("DerivaX", DesplazamientosLab.CasoPorDefecto(t, "X", PISOS, H3))
        Assert.AreEqual("DerivaX", DesplazamientosLab.CasoPorDefecto(t, "Y", PISOS, H3))
    End Sub

    Private Shared Function MaxOverAvg() As DataTable
        Dim dt = Tabla("Story", "Output Case", "Case Type", "Step Type", "Direction", "Maximum", "Average", "Ratio")
        For i = 10 To 1 Step -1
            dt.Rows.Add($"P{i}", "SX", "LinStatic", "", "X", U_B(i).ToString("R", Globalization.CultureInfo.InvariantCulture), U_B(i).ToString("R", Globalization.CultureInfo.InvariantCulture), "1")
        Next
        Return dt
    End Function

    <TestMethod>
    Public Sub Preferida_DesplazamientosAntesQueDerivas()
        Dim sd = DesplazamientosLab.Leer(StoryDriftsE23(), "Story Drifts")
        Dim mx = DesplazamientosLab.Leer(MaxOverAvg(), "Story Max Over Avg Displacements")
        Assert.AreSame(mx, DesplazamientosLab.Preferida({sd, mx}))
        Assert.IsNull(DesplazamientosLab.Preferida({sd}), "Story Drifts no es la hoja que se guarda")
    End Sub

    <TestMethod>
    Public Sub Proyecto_GuardaLosDesplazamientosYLosRelee()
        Dim proy As New Proyecto
        Assert.IsFalse(DesplazamientosLab.ProyectoTieneDesplazamientos(proy), "proyecto nuevo: hay que pedirla")
        Dim mx = DesplazamientosLab.Leer(MaxOverAvg(), "Story Max Over Avg Displacements")
        Assert.IsTrue(DesplazamientosLab.GuardarEnProyecto(proy, mx, "Story Max Over Avg Displacements"))
        Assert.IsTrue(DesplazamientosLab.ProyectoTieneDesplazamientos(proy))
        Assert.IsFalse(DesplazamientosLab.GuardarEnProyecto(proy, DesplazamientosLab.Leer(StoryDriftsE23(), "Story Drifts"), "Story Drifts"))
        Dim l = DesplazamientosLab.DesdeProyecto(proy)
        Assert.AreEqual(1, l.Count)
        Assert.IsTrue(l(0).DelProyecto)
        Assert.AreEqual("Story Max Over Avg Displacements (proyecto)", l(0).Hoja)
        Assert.AreEqual(0.285, DesplazamientosLab.Perfil(l(0), "SX", "X", PISOS, H3)(10), 0.0000001)
    End Sub

    <TestMethod>
    Public Sub Proyecto_SobreviveAGuardarYAbrirElEsm()
        Dim proy As New Proyecto
        DesplazamientosLab.GuardarEnProyecto(proy, DesplazamientosLab.Leer(MaxOverAvg(), "Story Max Over Avg Displacements"), "Story Max Over Avg Displacements")
        Dim bf As New Runtime.Serialization.Formatters.Binary.BinaryFormatter()
        Dim copia As cTablasETABS
        Using ms As New IO.MemoryStream()
            bf.Serialize(ms, proy.TablasEtabs)
            ms.Position = 0
            copia = DirectCast(bf.Deserialize(ms), cTablasETABS)
        End Using
        Assert.AreEqual("Story Max Over Avg Displacements", copia.HojaDesplazPiso)
        Assert.AreEqual(10, copia.TablaDesplazPiso.Rows.Count)
    End Sub

    ''' <summary>
    ''' Punta a punta: el muro de referencia disfrazado de muro del proyecto + Story Drifts hechas con
    ''' su forma deformada → el método D da exactamente lo del caso B del documento.
    ''' </summary>
    <TestMethod>
    Public Sub PuntaAPunta_MuroDelProyectoConStoryDrifts_IgualAlCasoB()
        Dim t = DesplazamientosLab.Leer(StoryDriftsE23(), "Story Drifts")
        Dim m As New Muro With {.Label = "MW-REF", .Direccion = eNumeradores.eDireccion.X, .Hw = 30.0F}
        For i = 0 To 9
            m.Lista_Secciones.Add(New SeccionMuro With {.Piso = $"P{i + 1}", .Coor_Z_Bot = 3.0F * i, .Coor_Z_Top = 3.0F * (i + 1),
                                                         .Lw_Planos = 4.0F, .tw_Planos = 0.25F, .fc = 28, .fy = 420})
        Next
        Dim r = MuroLabFactory.Crear(m, New cMuros With {.D_Techo_X = 0.285F}, eNumeradores.eDisipasion.DES)
        CollectionAssert.AreEqual(PISOS, r.Pisos)
        CollectionAssert.AreEqual(H3, r.Alturas)
        Dim u = DesplazamientosLab.Perfil(t, "DerivaX", "X", r.Pisos, r.Alturas)
        For i = 0 To 10 : r.Muro.Niveles(i).U = u(i) : Next
        Dim d = New MetodoD_CurvaturaDesplazamientos().Evaluar(r.Muro, New ParametrosLabEB())
        Assert.AreEqual(0.001622222, d.Niveles(1).Magnitud, 0.000000001)
        Assert.AreEqual(1.849315, d.Niveles(1).Clim, 0.000001)
        Assert.AreEqual(3.857143, d.Niveles(2).Clim, 0.000001)
    End Sub

End Class
