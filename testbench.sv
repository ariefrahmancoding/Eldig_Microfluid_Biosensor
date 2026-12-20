`timescale 1ns / 1ps

module tb_biosensor;
    reg clk;
    reg reset;
    reg sel_fsm;
    reg [8:1] S;
    wire [5:1] A_out;

    // Hubungkan ke modul desain
    microfluidic_biosensor_ctrl uut (
        .clk(clk),
        .reset(reset),
        .sel_fsm(sel_fsm),
        .S(S),
        .A_out(A_out)
    );

    // Pembangkit sinyal Clock (periode 10 ns)
    always #5 clk = ~clk;

    initial begin
        // Simpan file gelombang untuk EPWave
        $dumpfile("dump.vcd");
        $dumpvars(0, tb_biosensor);

        // Inisialisasi awal
        clk = 0; reset = 1; sel_fsm = 1; S = 8'b00000000;
        #12 reset = 0;

        // Skenario 1: Chamber kosong (S6=1, S8=1, S7=0, S2=0) -> Pompa A1 harus ON (1)
        S = 8'b10100000; // Urutan bit [S8 S7 S6 S5 S4 S3 S2 S1]
        #15 $display("Skenario 1 (Chamber Kosong)  | S=%b -> A_out(A5..A1)=%b | Pompa A1=%b", S, A_out, A_out[1]);

        // Skenario 2: Air masuk & suhu hangat (S7=1, S3=1, S4=1, S2=1) -> Servo A2 harus ON (1)
        S = 8'b11101111;
        #15 $display("Skenario 2 (Reaksi/Inkubasi) | S=%b -> A_out(A5..A1)=%b | Servo A2=%b", S, A_out, A_out[2]);

        // Skenario 3: Hasil positif terdeteksi (S5=1, S7=1, S8=1) -> Buzzer A5 harus ON (1)
        S = 8'b11111111;
        #15 $display("Skenario 3 (Hasil Positif)   | S=%b -> A_out(A5..A1)=%b | Buzzer A5=%b", S, A_out, A_out[5]);

        #20 $finish;
    end
endmodule
