Imports System.Reflection
Imports System.Windows.Forms
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO

''' <summary>Parámetros de diseño de muros: opción "LV por demanda" y grupos de botones independientes.</summary>
<TestClass>
Public Class MurosOpcionesFormTests

    Private _anterior As Proyecto

    <TestInitialize>
    Public Sub Preparar()
        _anterior = Form_00_PaginaPrincipal.proyecto
        Form_00_PaginaPrincipal.proyecto = New Proyecto()
        Form_00_PaginaPrincipal.proyecto.Elementos.Muros.Opt_Validado_Usuario = True
    End Sub

    <TestCleanup>
    Public Sub Restaurar()
        Form_00_PaginaPrincipal.proyecto = _anterior
    End Sub

    Private Shared Function Ctl(Of T)(f As Form, nombre As String) As T
        Return CType(CObj(f.GetType().GetField(nombre, BindingFlags.NonPublic Or BindingFlags.Instance).GetValue(f)), T)
    End Function

    Private Shared Sub Llamar(f As Form, metodo As String)
        f.GetType().GetMethod(metodo, BindingFlags.NonPublic Or BindingFlags.Instance).Invoke(f, {Nothing, EventArgs.Empty})
    End Sub

    Private Shared Function Abrir(respuesta As Boolean, avisos As List(Of Boolean)) As Form_Muros_Opciones
        Dim f As New Form_Muros_Opciones()
        f.ConfirmarLvDemanda = Function()
                                   avisos.Add(respuesta)
                                   Return respuesta
                               End Function
        Llamar(f, "FormOnLoad")
        Return f
    End Function

    <TestMethod>
    Public Sub ElegirDeformaciones_AvisaYSiAceptaQuedaGuardado()
        Dim cm = Form_00_PaginaPrincipal.proyecto.Elementos.Muros
        cm.Opt_Metodo_EB = cMuros.eMetodoEB.Ambos
        Dim avisos As New List(Of Boolean)
        Using f = Abrir(True, avisos)
            Assert.IsFalse(Ctl(Of CheckBox)(f, "_chkLvDemanda").Enabled)
            Ctl(Of RadioButton)(f, "_rbMetodoDef").Checked = True
            Ctl(Of RadioButton)(f, "_rbChqTodos").Checked = True   ' antes desmarcaba el criterio
            Llamar(f, "OnOK")
        End Using
        Assert.AreEqual(1, avisos.Count, "un solo aviso")
        Assert.AreEqual(cMuros.eMetodoEB.Deformaciones, cm.Opt_Metodo_EB)
        Assert.AreEqual(cMuros.eChequeoC.TodosPisos, cm.Opt_Chequeo_C)
        Assert.IsTrue(cm.LvReportePorDemanda())

        ' Reabrir no vuelve a avisar ni pierde lo guardado; cambiar de criterio apaga la opción.
        Using f = Abrir(True, avisos)
            Assert.AreEqual(1, avisos.Count)
            Assert.IsTrue(Ctl(Of CheckBox)(f, "_chkLvDemanda").Checked)
            Llamar(f, "OnOK")
            Assert.IsTrue(cm.LvReportePorDemanda())
        End Using
        Using f = Abrir(True, avisos)
            Ctl(Of RadioButton)(f, "_rbMetodoAmbos").Checked = True
            Llamar(f, "OnOK")
        End Using
        Assert.AreEqual(1, avisos.Count)
        Assert.IsFalse(cm.Opt_LV_Reporte_Demanda)
    End Sub

    <TestMethod>
    Public Sub SiNoAcepta_QuedaDeformacionesConLaSumaDePisos()
        Dim cm = Form_00_PaginaPrincipal.proyecto.Elementos.Muros
        cm.Opt_Metodo_EB = cMuros.eMetodoEB.Ambos
        Dim avisos As New List(Of Boolean)
        Using f = Abrir(False, avisos)
            Ctl(Of RadioButton)(f, "_rbMetodoDef").Checked = True
            Ctl(Of CheckBox)(f, "_chkLvDemanda").Checked = True    ' insiste y vuelve a decir que no
            Assert.IsFalse(Ctl(Of CheckBox)(f, "_chkLvDemanda").Checked)
            Llamar(f, "OnOK")
        End Using
        Assert.AreEqual(2, avisos.Count)
        Assert.AreEqual(cMuros.eMetodoEB.Deformaciones, cm.Opt_Metodo_EB)
        Assert.IsFalse(cm.LvReportePorDemanda())
    End Sub

End Class
