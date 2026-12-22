const link = (name: string, host: string) => ({ name, host });

export const UIT_LINK_GROUPS = [
  {
    title: 'Nhà trường',
    links: [
      link('Trang chủ UIT', 'www.uit.edu.vn'),
      link('Tuyển sinh', 'tuyensinh.uit.edu.vn'),
      link('Công tác Sinh viên', 'ctsv.uit.edu.vn'),
      link('Thư viện', 'thuvien.uit.edu.vn'),
    ],
  },
  {
    title: 'Học tập',
    links: [
      link('Cổng thông tin đào tạo', 'daa.uit.edu.vn'),
      link('Cổng sinh viên', 'student.uit.edu.vn'),
      link('Courses', 'courses.uit.edu.vn'),
    ],
  },
  {
    title: 'Khoa',
    links: [
      link('Công nghệ Phần mềm', 'se.uit.edu.vn'),
      link('Khoa học Máy tính', 'cs.uit.edu.vn'),
      link('Hệ thống Thông tin', 'fis.uit.edu.vn'),
      link('Kỹ thuật Máy tính', 'fce.uit.edu.vn'),
      link('Khoa học và Kỹ thuật Thông tin', 'fit.uit.edu.vn'),
      link('Mạng máy tính và Truyền thông', 'nc.uit.edu.vn'),
    ],
  },
];
