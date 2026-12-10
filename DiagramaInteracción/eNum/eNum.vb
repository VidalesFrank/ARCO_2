<Serializable>
Public Class eNumeradores
    Public Enum eSistemaEstructural
        Porticos
        Combinado
        MCR
    End Enum

    Public Class Sistema
        Public Property NameSistema As String

        Public Sub New(Sistema As String)
            Me.NameSistema = Sistema
        End Sub
    End Class

    Public Enum eDireccion
        X
        Y
    End Enum

    Public Enum eTipoMuro
        Protagonico
        Complemento
    End Enum

    Public Enum eDisipasion
        DES
        DMO
        DMI
    End Enum

    Public Enum eAMZ
        ALTA
        INTERMEDIA
        BAJA
    End Enum

    Public Enum eGrupoSuelo
        A
        B
        C
        D
        E
        F
    End Enum

    Public Enum eGrupoUso
        I
        II
        III
        IV
    End Enum

    ''' <summary>Veredicto NSR-10 A.6.2 para el índice de estabilidad Q por piso.
    ''' Ok (Q ≤ 0.10), Amplificar (0.10 &lt; Q ≤ 0.30, aplicar factor 1/(1-Q)),
    ''' Rediseñar (Q &gt; 0.30, el sistema es inestable). Lo exporta el plugin NSR-10
    ''' para ETABS (snapshot P-Δ, v1.1 del esquema).</summary>
    Public Enum eVeredictoPDelta
        Desconocido
        Ok
        Amplificar
        Rediseñar
    End Enum

    Public Enum eResponsables
        Mayra
        Alejandra
        Frank
        Anlly
        Natali
        Otros
    End Enum

    Public Class Persona
        Public Property NombreCompleto As String

        Public Sub New(nombreCompleto As String)
            Me.NombreCompleto = nombreCompleto
        End Sub
    End Class

    Public Enum ColumnaFuerzas
        Piso = 0
        Label = 1
        Combinacion = 2
        Location = 3
        P = 4
        V2 = 5
        V3 = 6
        T = 7
        M2 = 8
        M3 = 9
    End Enum

    Public Enum MallaTipo
        None
        D_84
        D_106
        D_131
        D_158
        D_188
        D_221
        D_257
        D_295
        D_335
    End Enum

    Public Enum BarraTipo
        None
        Num_2
        Num_3
        Num_4
        Num_5
        Num_6
        Num_7
        Num_8
        Num_10
        Users
    End Enum

    Public Enum T_Seccion
        Rectangular
        T
        L
        Circular
    End Enum


    Public Enum TipoCombinacion
        ServicioEstatica
        ServicioDinamica
        UltimaEstatica
        UltimaDinamica
    End Enum

    Public Property Tipo As TipoCombinacion


    Public Enum eDireccionRefuerzo
        L1
        L2
    End Enum

    Public Enum eTipoRefuerzo
        Superior
        Inferior
    End Enum

    Public Enum PosicionTramoViga
        Izquierda = 0
        Centro = 1
        Derecha = 2
    End Enum

    Public Enum TipoResultadoFlexionViga
        Base
        Actual
    End Enum



    ''' <summary>
    ''' Posición de una zapata dentro del contorno de la cimentación. Define el
    ''' perímetro crítico de punzonamiento y el factor alfa_s de NSR-10 C.11.11:
    ''' el perímetro es cerrado en una zapata central, y abierto en las de borde,
    ''' donde el cono de falla no puede desarrollarse hacia afuera del edificio.
    '''
    '''   Central     4 lados, alfa_s = 40
    '''   Medianera   3 lados, alfa_s = 30
    '''   Esquinera   2 lados, alfa_s = 20
    ''' </summary>
    Public Enum eTipoApoyoZapata
        Central = 0
        Medianera = 1
        Esquinera = 2
    End Enum

    ''' <summary>
    ''' Refuerzo transversal de secciones circulares (pilas). Gobierna φ en
    ''' compresión (C.9.3.2.2: 0.65 estribos / 0.75 espiral) y el tope de
    ''' Pn,max (C.10.3.6: 0.80·P₀ estribos / 0.85·P₀ espiral).
    ''' Cerrados = 0 es el valor de los .esm viejos: el lado seguro.
    ''' </summary>
    Public Enum eTransversalCircular
        EstribosCerrados = 0
        Espiral = 1
    End Enum

End Class
