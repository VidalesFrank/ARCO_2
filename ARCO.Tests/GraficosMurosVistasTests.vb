Imports System.Collections.Generic
Imports System.Drawing
Imports System.IO
Imports System.Reflection
Imports System.Windows.Forms
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports ARCO
Imports ARCO.eNumeradores

''' <summary>
''' Dashboard de muros: las vistas "Ficha del edificio" y "Mapa ALR–cortante"
''' se arman con datos reales sin excepciones. Deja una captura de cada vista
''' en %TEMP%\arco_dash_*.png para revisarla a ojo.
''' </summary>
<TestClass>
Public Class GraficosMurosVistasTests

    Private Shared Function MuroDe(nombre As String, dir As eDireccion, lw As Single, tw As Single,
                                   vu As Single, alrD As Single, h As Single, prot As Boolean, porc As Single) As Muro
        Dim m As New Muro With {.Name = nombre, .Label = nombre, .Direccion = dir, .ALR_D = alrD, .ALR_G = alrD * 0.6F,
                                .TipoMuro = If(prot, eTipoMuro.Protagonico, eTipoMuro.Complemento), .Porc_Vs = porc,
                                .Lista_Secciones = New List(Of SeccionMuro)}
        For i = 0 To 3
            m.Lista_Secciones.Add(New SeccionMuro With {.Name = nombre, .Piso = "P" & (i + 1),
                .Coor_Z_Bot = i * h / 4, .Coor_Z_Top = (i + 1) * h / 4,
                .Lw_Planos = lw, .tw_Planos = tw, .fc = 28, .Vu = vu * (1 - i * 0.2F)})
        Next
        Return m
    End Function

    <TestMethod>
    Public Sub VistasFichaYMapa_SeArmanYSeCapturan()
        Dim p = Form_00_PaginaPrincipal.proyecto
        Dim agregados = New List(Of Muro) From {
            MuroDe("MX-1", eDireccion.X, 6.0F, 0.3F, 2600, 0.18F, 40, True, 0.42F),
            MuroDe("MX-2", eDireccion.X, 5.0F, 0.25F, 1900, 0.24F, 40, True, 0.33F),
            MuroDe("MX-3", eDireccion.X, 2.5F, 0.2F, 700, 0.38F, 40, False, 0.25F),
            MuroDe("MY-1", eDireccion.Y, 8.0F, 0.3F, 4200, 0.12F, 40, True, 0.55F),
            MuroDe("MY-2", eDireccion.Y, 22.0F, 0.25F, 3500, 0.08F, 30, False, 0.3F),
            MuroDe("MY-3", eDireccion.Y, 3.0F, 0.2F, 2100, 0.29F, 40, False, 0.15F)}
        p.Elementos.Muros.Lista_Muros.AddRange(agregados)
        p.Elementos.Muros.Densidad_X = 0.021F : p.Elementos.Muros.Densidad_Y = 0.027F
        p.Elementos.Muros.IM_X = 0.00525F : p.Elementos.Muros.IM_Y = 0.00675F

        Dim f As New Form_Graficos_Muros()
        Try
            f.ShowInTaskbar = False
            f.StartPosition = FormStartPosition.Manual
            f.Location = New Point(-4000, 0)
            f.Show()
            Application.DoEvents()

            Dim t = GetType(Form_Graficos_Muros)
            Dim campoVista = t.GetField("_vista", BindingFlags.NonPublic Or BindingFlags.Instance)
            Dim reconstruir = t.GetMethod("Reconstruir", BindingFlags.NonPublic Or BindingFlags.Instance)
            Dim tipoVista = t.GetNestedType("Vista", BindingFlags.NonPublic)

            For Each nombre In {"Ficha", "Mapa"}
                campoVista.SetValue(f, [Enum].Parse(tipoVista, nombre))
                reconstruir.Invoke(f, Nothing)
                Application.DoEvents()
                Using bmp As New Bitmap(f.Width, f.Height)
                    f.DrawToBitmap(bmp, New Rectangle(0, 0, f.Width, f.Height))
                    bmp.Save(Path.Combine(Path.GetTempPath(), $"arco_dash_{nombre}.png"))
                End Using
            Next
        Finally
            f.Close()
            f.Dispose()
            For Each m In agregados : p.Elementos.Muros.Lista_Muros.Remove(m) : Next
        End Try
    End Sub

End Class
