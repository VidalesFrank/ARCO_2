Imports ARCO.Funciones_00_Varias

''' <summary>
''' Cálculo del módulo Muros No Estructurales (fuerza sísmica Fp, NSR-10 A.9),
''' sacado de Form_05_MurosNoEstructurales (2026-11-28).
'''
''' Hasta esa fecha el cálculo existía DOS veces con fórmulas distintas:
'''   • Calcular (Button2_Click):  d = B/2 (H = B, r = B/2), Mu = Fp·hw/8,
'''     antepechos de 0.6 a 2.0 m.
'''   • Cambio de barra (C_Refuerzo): d = B_Efec (r = 0), sin inyectar
'''     Mu = Fp·hw/2 y Vu = Fp, antepechos de 0.6 a 1.7 m.
''' Calcular terminaba seleccionando una barra, y eso disparaba el segundo
''' cálculo y pisaba el primero, salvo si el combo ya estaba en esa barra: el
''' primer y el segundo Calcular daban resultados distintos. El ingeniero
''' confirmó las fórmulas de Calcular, que son las únicas que quedan.
''' </summary>
Public Class MNEService

    ''' <summary>
    ''' Espesor efectivo: sin inyectar, el bloque de 0.10 / 0.12 / 0.15 m trabaja
    ''' con 0.066 / 0.071 / 0.090 m; inyectado, el espesor completo.
    ''' </summary>
    Public Shared Function EspesorEfectivo(B As Single, sinInyectar As Boolean) As Single
        Dim B_Efec As Single = B
        If sinInyectar Then
            If Format(B, "##,##0.00") = 0.1 Then
                B_Efec = 0.066
            ElseIf Format(B, "##,##0.00") = 0.12 Then
                B_Efec = 0.071
            ElseIf Format(B, "##,##0.00") = 0.15 Then
                B_Efec = 0.09
            End If
        End If
        Return B_Efec
    End Function

    ''' <summary>
    ''' Divisorios piso por piso (del último al primero) y la tabla de
    ''' antepechos, con los datos ya guardados en <paramref name="p"/>.
    ''' areaBarra = área de la barra de flexión elegida [mm²] (solo cambia la
    ''' separación). Devuelve Hn = suma de las alturas de piso.
    ''' </summary>
    Public Shared Function Calcular(p As Proyecto_MNE, alturas As List(Of Single), areaBarra As Single) As Single
        Dim N_Pisos As Integer = alturas.Count
        Dim B As Single = p.B, B_Efec As Single = p.B_Efect, fm As Single = p.fm

        p.Lista_Antepechos.Clear()
        p.Lista_Divisorios.Clear()
        p.Muro_Divisorio = True
        p.Muro_Antepecho = False
        p.Lista_Alturas_Pisos = alturas

        ' Alturas acumuladas desde la base (hxAcum(i) = altura hasta el piso i+1)
        Dim hxAcum As New List(Of Single)
        Dim cumul As Single = 0
        For k = 0 To N_Pisos - 1
            cumul += alturas(k)
            hxAcum.Add(cumul)
        Next
        Dim Hn As Single = hxAcum(N_Pisos - 1)

        ' Vu máximo de divisorios. Se compara contra el valor ya formateado a 2
        ' decimales, como hacía el formulario contra el texto del TextBox.
        Dim vuTxt As String = "0.00"
        For i = N_Pisos To 1 Step -1
            Dim hw_i As Single = alturas(i - 1)
            Dim hx_i As Single = hxAcum(i - 1)
            Dim Wm As Single = B * p.Peso_Especifico * hw_i
            Dim ax As Single
            If hx_i <= p.Heq Then
                ax = p.As_ + (p.Sa - p.As_) * hx_i / p.Heq
            Else
                ax = p.Sa * hx_i / p.Heq
            End If
            Dim Fp As Single = Math.Max(ax * p.ap * Wm / p.Rp, p.Aa * p.Imp * Wm / 2)
            Dim Mu As Single = Fp * hw_i / 8
            Dim Vu As Single = Fp / 2

            Dim Acero = DiseñoFlexion(420, fm, 1000, B * 1000, 0.5 * B * 1000, Mu, 1.4 / 420, 0.25 * Math.Sqrt(fm) / 420)

            If Vu > Convert.ToSingle(vuTxt) Then
                vuTxt = Format(Vu, "##,##0.00")
                p.Vu_Divisorio = Vu
            End If

            Dim Nivel As New Proyecto_MNE.Divisorio
            Nivel.Piso = i
            Nivel.Hw = hw_i
            Nivel.Hx = hx_i
            Nivel.b = B
            Nivel.Wm = Wm
            Nivel.ax = ax
            Nivel.Fp = Fp
            Nivel.Presion = Fp / hw_i
            Nivel.Mu = Mu
            Nivel.Vu = Vu
            Nivel.Acero = Acero
            Nivel.Separacion = areaBarra / Acero
            p.Lista_Divisorios.Add(Nivel)
        Next

        p.Muro_Antepecho = True
        p.Muro_Divisorio = False

        For i = 0.6 To 2.0 Step 0.1
            Dim Mu As Single = 1.6 * i
            Dim Acero = DiseñoFlexion(420, fm, 1000, B * 1000, 0.5 * B * 1000, Mu, 1.4 / 420, 0.25 * Math.Sqrt(fm) / 420)

            Dim Muro_ As New Proyecto_MNE.Antepecho
            Muro_.Altura = i
            Muro_.b = B
            Muro_.B_Efec = B_Efec
            Muro_.Am = 1 * B_Efec
            Muro_.Mu = Mu
            Muro_.Vu = 1.6
            Muro_.Acero = Acero
            Muro_.Separacion = areaBarra / Acero
            p.Lista_Antepechos.Add(Muro_)
        Next
        p.Vu_Antepecho = 1.6

        p.Vn = 0.6 * p.B_Efect * Math.Sqrt(p.fm) * 1000 / 6
        Return Hn
    End Function

End Class
