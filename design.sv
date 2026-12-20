// Modul Logika Klasik & FSM Biosensor Mikrofluida (ELDIG - Arief Rahman)
module microfluidic_biosensor_ctrl (
    input wire clk,
    input wire reset,
    input wire sel_fsm,        // MUX 2:1 (0 = Klasik, 1 = Flip-Flop D)
    input wire [8:1] S,        // S1..S8 input biner sensor & status chip
    output reg [5:1] A_out     // A1..A5 output aktuator
);

    wire [5:1] C; // Jalur Klasik Kombinasional (hasil K-Map PDF)
    reg  [5:1] F; // Jalur Flip-Flop D (FSM tersinkron)

    // Persamaan Sum-of-Products (SOP) dari laporan PDF:
    assign C[1] = (~S[4] & ~S[5] & S[7]) | (~S[2] & S[6] & S[8]); // A1: Pompa (Relay)
    assign C[2] = (~S[5] & ~S[6]) | (S[2] & S[3] & S[4]);         // A2: Valve (Servo)
    assign C[3] = (S[4] & S[5] & S[6]) | (S[1] & S[4]);           // A3: Indikator Eksitasi
    assign C[4] = (~S[5] & ~S[6]) | (~S[1] & ~S[6]);              // A4: Kontrol Heater
    assign C[5] = (~S[6] & ~S[7]) | (S[5] & S[7] & S[8]);         // A5: Alarm (Buzzer)

    // Realisasi Flip-Flop D (D = Q+ = C)
    always @(posedge clk or posedge reset) begin
        if (reset)
            F <= 5'b00000;
        else
            F <= C;
    end

    // MUX 2:1 (Y = SEL' . C + SEL . F)
    always @(*) begin
        if (sel_fsm == 1'b0)
            A_out = C;
        else
            A_out = F;
    end

endmodule
